using System.Text;
using PolhemMd.Documents;

namespace PolhemMd.GitHub;

/// <summary>
/// Brings a change of a file to GitHub: committed to its branch when the user may, and else through a new branch and a
/// pull request, in the user's fork when they may not write to the repository.
/// </summary>
internal sealed class GitHubSubmitter(GitHubClient client, Func<TimeSpan, CancellationToken, Task>? delay = null)
{
    // How often a commit is tried again after the branch moved on for a change of other files.
    private const int CommitTries = 5;

    // A new fork is filled in a moment; its branch is asked for this often, this far apart.
    private const int ForkTries = 10;
    private static readonly TimeSpan s_forkWait = TimeSpan.FromSeconds(2);

    // A branch name taken is tried again with a number after it, up to this one.
    private const int BranchNumbers = 20;

    private readonly Func<TimeSpan, CancellationToken, Task> _delay = delay ?? Task.Delay;

    /// <summary>Chooses how the change goes to the file's branch: directly when nothing GitHub says keeps it from it.</summary>
    /// <exception cref="GitHubException">GitHub could not be asked.</exception>
    public async Task<GitHubSubmitPlan> PlanAsync(GitHubFile file, CancellationToken cancellationToken)
    {
        var branch = SuggestBranch(file);
        var repository = await client.RepositoryAsync(file.Owner, file.Repository, cancellationToken);
        if (repository.CanPush == false)
        {
            return new GitHubSubmitPlan(Direct: false, Fork: true, branch);
        }
        bool needsPullRequest;
        try
        {
            needsPullRequest = await client.BranchNeedsPullRequestAsync(file.Owner, file.Repository, file.Branch, cancellationToken);
        }
        catch (GitHubException ex) when (ex.Failure is GitHubFailure.NotFound or GitHubFailure.Refused)
        {
            // When the rules cannot be read, the change is tried directly, and a refusal sends it to a pull request.
            needsPullRequest = false;
        }
        return new GitHubSubmitPlan(!needsPullRequest, Fork: false, branch);
    }

    /// <summary>Submits the file's new text, as the plan says.</summary>
    /// <param name="original">The file as it was read, which the change was made to.</param>
    /// <param name="text">The new text.</param>
    /// <param name="addedFiles">Other files the change adds, by their paths in the repository, such as the images pasted into the file.</param>
    /// <param name="message">The commit message; its first line is the pull request's title.</param>
    /// <param name="plan">How the change goes to the branch.</param>
    /// <param name="branch">The pull request's branch, as the user named it.</param>
    /// <param name="cancellationToken">Cancels the submission.</param>
    /// <exception cref="GitHubException">GitHub refused the change, or could not be asked.</exception>
    public async Task<GitHubSubmitResult> SubmitAsync(GitHubFileContent original, DocumentText text, IReadOnlyDictionary<string, byte[]> addedFiles, string message, GitHubSubmitPlan plan, string branch, CancellationToken cancellationToken)
    {
        var change = new Change(original, text, addedFiles, message);
        if (!plan.Direct)
        {
            return await PullRequestAsync(change, plan.Fork, branch, refused: false, cancellationToken);
        }
        try
        {
            return await CommitAsync(change, cancellationToken);
        }
        catch (GitHubException ex) when (ex.Failure == GitHubFailure.Refused)
        {
            // A branch's protection rules, which the app cannot read, refused the change; it goes through a pull request.
            return await PullRequestAsync(change, fork: false, branch, refused: true, cancellationToken);
        }
    }

    /// <summary>
    /// Commits to the file's branch. When the branch moved on, the commit is tried again on its new head if the file
    /// itself is as it was read; a change of the file itself is a conflict.
    /// </summary>
    private async Task<GitHubSubmitResult> CommitAsync(Change change, CancellationToken cancellationToken)
    {
        var (original, text, addedFiles, message) = change;
        var file = original.File;
        var head = original.HeadOid;
        for (var i = 0; i < CommitTries; i++)
        {
            if (await client.CommitAsync(file, head, text, addedFiles, message, cancellationToken) is { } commit)
            {
                return new GitHubSubmitResult(GitHubSubmitOutcome.Committed, await AfterCommitAsync(file, text, commit, cancellationToken), null);
            }
            head = await client.BranchHeadAsync(file.Owner, file.Repository, file.Branch, cancellationToken);
            if (await client.FileShaAsync(file, head, cancellationToken) != original.BlobSha)
            {
                return new GitHubSubmitResult(GitHubSubmitOutcome.Conflict, null, null);
            }
        }
        throw new GitHubException(GitHubFailure.Other, "The branch kept changing; try again in a moment.");
    }

    private async Task<GitHubSubmitResult> PullRequestAsync(Change change, bool fork, string branch, bool refused, CancellationToken cancellationToken)
    {
        var (original, text, addedFiles, message) = change;
        var file = original.File;
        var target = fork
            ? await client.ForkAsync(file.Owner, file.Repository, cancellationToken)
            : new GitHubRepository(file.Owner, file.Repository, true);
        // The branch starts at the commit the file was read from, so the change applies to the text it was made to; any
        // change on GitHub since then shows in the pull request.
        var name = await CreateBranchAsync(target, branch, original.HeadOid, fork, cancellationToken);
        var onBranch = file.On(target.Owner, target.Name, name);
        var commit = await client.CommitAsync(onBranch, original.HeadOid, text, addedFiles, message, cancellationToken)
            ?? throw new GitHubException(GitHubFailure.Other, $"The branch {name} changed while the change was committed to it.");
        var content = await AfterCommitAsync(onBranch, text, commit, cancellationToken);
        var head = fork ? $"{target.Owner}:{name}" : name;
        var (title, body) = GitHubClient.SplitMessage(message);
        try
        {
            var page = await client.CreatePullRequestAsync(file, head, title, body, cancellationToken);
            return new GitHubSubmitResult(GitHubSubmitOutcome.PullRequestOpened, content, page, refused);
        }
        catch (GitHubException ex) when (fork && ex.Failure is GitHubFailure.Refused or GitHubFailure.NotInstalled or GitHubFailure.NotFound)
        {
            // NOTE: the app may open a pull request only in a repository it is installed on, which another's repository
            // seldom is; GitHub's own page then opens it, with the change already on the branch.
            return new GitHubSubmitResult(GitHubSubmitOutcome.PullRequestToOpen, content, CompareAddress(file, head), refused);
        }
    }

    /// <summary>Makes the branch, with a number after the name when one by that name exists, and returns its name.</summary>
    private async Task<string> CreateBranchAsync(GitHubRepository repository, string branch, string commit, bool fork, CancellationToken cancellationToken)
    {
        for (var number = 1; number <= BranchNumbers; number++)
        {
            var name = number == 1 ? branch : $"{branch}-{number}";
            if (await TryCreateBranchAsync(repository, name, commit, fork, cancellationToken))
            {
                return name;
            }
        }
        throw new GitHubException(GitHubFailure.Refused, $"Branches named {branch} already exist.");
    }

    /// <summary>
    /// Makes the branch; returns <see langword="false"/> when one by that name exists. In a fork just made, which is not
    /// ready for a branch at once, it tries again a few times.
    /// </summary>
    private async Task<bool> TryCreateBranchAsync(GitHubRepository repository, string name, string commit, bool fork, CancellationToken cancellationToken)
    {
        var attempt = 1;
        while (true)
        {
            try
            {
                return await client.CreateBranchAsync(repository.Owner, repository.Name, name, commit, cancellationToken);
            }
            catch (GitHubException ex) when (fork && attempt < ForkTries && ex.Failure is GitHubFailure.NotFound or GitHubFailure.Refused)
            {
                attempt++;
                await _delay(s_forkWait, cancellationToken);
            }
        }
    }

    private async Task<GitHubFileContent> AfterCommitAsync(GitHubFile file, DocumentText text, string commit, CancellationToken cancellationToken)
    {
        var sha = await client.FileShaAsync(file, commit, cancellationToken)
            ?? throw new GitHubException(GitHubFailure.Other, "The committed file was not found.");
        return new GitHubFileContent(file, text, sha, commit);
    }

    /// <summary>GitHub's page that opens a pull request from <paramref name="head"/> into the file's branch.</summary>
    internal static Uri CompareAddress(GitHubFile file, string head) =>
        new(GitHubApp.Web, $"{Uri.EscapeDataString(file.Owner)}/{Uri.EscapeDataString(file.Repository)}/compare/{Uri.EscapeDataString(file.Branch)}...{Uri.EscapeDataString(head)}?expand=1");

    /// <summary>A branch name for a change of the file: <c>polhem-md/update-</c> and the file's name, in letters Git takes.</summary>
    internal static string SuggestBranch(GitHubFile file)
    {
        var stem = Path.GetFileNameWithoutExtension(file.Name).ToLowerInvariant();
        var name = new StringBuilder();
        foreach (var c in stem)
        {
            if (char.IsAsciiLetterOrDigit(c))
            {
                name.Append(c);
            }
            else if (name.Length > 0 && name[^1] != '-')
            {
                name.Append('-');
            }
        }
        var slug = name.ToString().Trim('-');
        return "polhem-md/update-" + (slug.Length == 0 ? "file" : slug);
    }

    /// <summary>Whether Git takes the text as a branch name.</summary>
    internal static bool IsValidBranch(string name) =>
        name.Length > 0 && name.Length <= 200
        && !name.StartsWith('/') && !name.EndsWith('/') && !name.EndsWith('.') && !name.EndsWith(".lock", StringComparison.Ordinal)
        && !name.Contains("..", StringComparison.Ordinal) && !name.Contains("//", StringComparison.Ordinal) && !name.Contains("@{", StringComparison.Ordinal)
        && !name.StartsWith('-') && name != "@"
        && name.All(c => c > ' ' && c != '\u007f' && c is not ('~' or '^' or ':' or '?' or '*' or '[' or '\\'))
        && name.Split('/').All(part => part.Length > 0 && !part.StartsWith('.'));

    /// <summary>The change submitted: the file as it was read, its new text, the files it adds, and the commit message.</summary>
    private sealed record Change(GitHubFileContent Original, DocumentText Text, IReadOnlyDictionary<string, byte[]> AddedFiles, string Message);
}
