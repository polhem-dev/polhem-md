using PolhemMd.Documents;
using PolhemMd.GitHub;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Workspaces;

namespace PolhemMd.Views;

/// <summary>
/// A GitHub repository as the window's workspace, opened as a folder is: its Markdown files listed by branch, each
/// opening to edit and submit. A dialog lists the repositories the app is installed on to pick from.
/// </summary>
internal sealed partial class DocumentWindow
{
    /// <summary>
    /// Asks which repository to open, and opens it as the window's workspace at the branch last listed, or its default
    /// branch.
    /// </summary>
    public async Task OpenGitHubRepositoryAsync()
    {
        var repository = await GitHubRepositoryDialog.ShowAsync(
            this,
            _appSession.GitHubSession,
            () => _appSession.GitHubClient,
            () => _appSession.ShowConnection(this, ConnectionService.GitHub));
        if (repository is not null)
        {
            await ListRepositoryAsync(repository, _appSession.LastBranch(repository));
        }
    }

    /// <summary>
    /// Lists the Markdown files of a branch of the repository, its default branch when none is given, in the explorer. A
    /// workspace other than the repository is replaced, its tabs closed first; nothing changes when that is cancelled.
    /// With <paramref name="quiet"/>, as when a window is restored, the sidebar stays as it was, and a repository that
    /// cannot be listed is left without a message.
    /// </summary>
    internal async Task ListRepositoryAsync(GitHubRepository repository, string? branch, bool quiet = false)
    {
        GitHubRepository shown;
        IReadOnlyList<string> branches;
        (IReadOnlyList<string> Paths, bool Truncated) files;
        try
        {
            using (_active.ShowGitHubProgress(Loc.F(nameof(Strings.GitHub_Listing), repository.FullName)))
            {
                (shown, branch, branches, files) = await ReadRepositoryAsync(repository, branch);
            }
        }
        catch (GitHubException ex)
        {
            if (!quiet)
            {
                await GitHubFailureDialog.ShowAsync(this, _appSession, ex, new GitHubFile(repository.Owner, repository.Name, branch ?? repository.DefaultBranch ?? "main", string.Empty), nameof(Strings.GitHub_ListFailed));
            }
            return;
        }
        var before = Workspace as RepositoryWorkspace;
        if (!new RepositoryWorkspace(shown, branch).IsSamePlace(Workspace))
        {
            before = null;
            if (!await CloseWorkspaceTabsAsync())
            {
                return;
            }
        }
        _sidebar.ShowRepository(shown, branch, branches, GitHubTree.Build(files.Paths), files.Truncated);
        if (before is not null && before.Branch != branch)
        {
            await FollowBranchAsync(before, branch, files.Paths);
        }
        _appSession.RememberWorkspace(Workspace!);
        HighlightInSidebar(_active.Document);
        UpdateTitle();
        if (!quiet && (_panel != PanelFiles || !_showSidebar))
        {
            ShowPanel(PanelFiles);
        }
    }

    /// <summary>
    /// Asks GitHub for the repository, its default branch when it is not known, its branches and the Markdown files of
    /// <paramref name="branch"/>: its default branch when none is given, or when the one given is gone since.
    /// </summary>
    private async Task<(GitHubRepository Shown, string Branch, IReadOnlyList<string> Branches, (IReadOnlyList<string> Paths, bool Truncated) Files)> ReadRepositoryAsync(
        GitHubRepository repository, string? branch)
    {
        var client = _appSession.GitHubClient;
        var shown = repository.DefaultBranch is null ? await client.RepositoryAsync(repository.Owner, repository.Name, CancellationToken.None) : repository;
        var listed = branch ?? shown.DefaultBranch ?? "main";
        var branches = await client.BranchesAsync(shown.Owner, shown.Name, CancellationToken.None);
        if (!branches.Contains(listed, StringComparer.Ordinal) && branches.Count > 0)
        {
            // A branch remembered from before may be gone since.
            listed = shown.DefaultBranch is { } fallback && branches.Contains(fallback, StringComparer.Ordinal) ? fallback : branches[0];
        }
        var head = await client.BranchHeadAsync(shown.Owner, shown.Name, listed, CancellationToken.None);
        var files = await client.MarkdownPathsAsync(shown.Owner, shown.Name, head, CancellationToken.None);
        return (shown, listed, branches, files);
    }

    /// <summary>
    /// Moves the tabs of the branch switched from to <paramref name="branch"/>: a file without changes is read again from
    /// the new branch, or closes when the branch does not have it, with one note in the status bar. A file with changes
    /// not yet submitted stays on its branch, outside the workspace, where it can still be submitted.
    /// </summary>
    private async Task FollowBranchAsync(RepositoryWorkspace before, string branch, IReadOnlyList<string> paths)
    {
        var present = paths.ToHashSet(StringComparer.Ordinal);
        var closed = new List<string>();
        foreach (var tab in _tabs.Where(t => before.Contains(t.Document) && !t.Document.IsDirty).ToList())
        {
            var file = tab.Document.GitHub!.File;
            if (present.Contains(file.Path))
            {
                await tab.OpenGitHubFileAsync(file with { Branch = branch }, quiet: true);
            }
            else
            {
                closed.Add(file.Name);
                RemoveTab(tab);
            }
        }
        _note = closed.Count == 0 ? null : Loc.F(nameof(Strings.Branch_Closed), branch, string.Join(", ", closed));
        UpdateStatus();
    }

    /// <summary>
    /// Opens a file of the repository in the sidebar, at the branch listed, to edit: in the preview tab when
    /// <paramref name="preview"/> is set, and else in a tab of its own, as <see cref="OpenFileHereAsync"/> does. A file
    /// open in any tab of any window is shown there instead.
    /// </summary>
    internal async Task OpenFromRepositoryAsync(string path, bool preview)
    {
        if (_sidebar.Repository is not { } repository || _sidebar.Branch is not { } branch)
        {
            return;
        }
        var file = new GitHubFile(repository.Owner, repository.Name, branch, path);
        if (_appSession.FindDocument(file) is { } open)
        {
            if (!preview)
            {
                open.IsPreview = false;
            }
            _appSession.ShowOpenDocument(file);
            return;
        }
        await OpenInTabAsync(preview, view => view.OpenGitHubFileAsync(file));
    }

    /// <summary>
    /// Opens a GitHub file from outside the sidebar, as File > Open Recent does, in a tab of its own; in Read in place of
    /// the document shown.
    /// </summary>
    /// <returns>Why the file could not be read, or <see langword="null"/> once it shows.</returns>
    internal async Task<GitHubFailure?> OpenGitHubFileAsync(GitHubFile file)
    {
        GitHubFailure? failure = null;
        await OpenInTabAsync(preview: false, async view => failure = await view.OpenGitHubFileAsync(file));
        return failure;
    }

    /// <summary>Whether the GitHub file is on the default branch of its repository, as far as the workspace knows it.</summary>
    private bool IsOnDefaultBranch(GitHubFile file) =>
        _sidebar.Repository is { DefaultBranch: { } branch } repository
            && string.Equals(repository.Owner, file.Owner, StringComparison.OrdinalIgnoreCase)
            && string.Equals(repository.Name, file.Repository, StringComparison.OrdinalIgnoreCase)
            && string.Equals(branch, file.Branch, StringComparison.Ordinal);

    /// <summary>
    /// Selects the document in the explorer when it is one of the workspace's files: a file on this computer under the
    /// folder, a Drive file in the Drive folder, or a GitHub file of the repository and branch shown.
    /// </summary>
    internal void HighlightInSidebar(MarkdownDocument document) =>
        _sidebar.Highlight(Workspace?.Contains(document) == true ? document.GitHub?.File.Path ?? document.Drive?.File.Id ?? document.Path : null);
}
