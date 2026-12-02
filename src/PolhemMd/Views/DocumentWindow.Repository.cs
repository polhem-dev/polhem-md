using PolhemMd.Documents;
using PolhemMd.GitHub;
using PolhemMd.Localization;
using PolhemMd.Settings;

namespace PolhemMd.Views;

/// <summary>
/// A GitHub repository in the sidebar, opened as a folder is: its Markdown files listed by branch, each opening to edit
/// and submit. Only a repository the user signed in to GitHub for and installed the app on can be opened.
/// </summary>
internal sealed partial class DocumentWindow
{
    /// <summary>Signs in to GitHub when needed, asks which repository to open, and lists its files in the sidebar.</summary>
    public async Task OpenGitHubRepositoryAsync()
    {
        if (!await _workspace.GitHubSession.IsSignedInAsync() && !await GitHubSignInDialog.ShowAsync(this, _workspace.GitHubSession))
        {
            return;
        }
        if (await GitHubRepositoryDialog.ShowAsync(this, _workspace.GitHubClient) is { } repository)
        {
            await ListRepositoryAsync(repository, repository.DefaultBranch);
        }
    }

    /// <summary>Lists the Markdown files of a branch of the repository, its default branch when none is given, in the sidebar.</summary>
    internal async Task ListRepositoryAsync(GitHubRepository repository, string? branch)
    {
        var client = _workspace.GitHubClient;
        GitHubRepository shown;
        IReadOnlyList<string> branches;
        (IReadOnlyList<string> Paths, bool Truncated) files;
        try
        {
            using (ShowGitHubProgress(Loc.F(nameof(Strings.GitHub_Listing), repository.FullName)))
            {
                shown = repository.DefaultBranch is null ? await client.RepositoryAsync(repository.Owner, repository.Name, CancellationToken.None) : repository;
                branch ??= shown.DefaultBranch ?? "main";
                branches = await client.BranchesAsync(shown.Owner, shown.Name, CancellationToken.None);
                var head = await client.BranchHeadAsync(shown.Owner, shown.Name, branch, CancellationToken.None);
                files = await client.MarkdownPathsAsync(shown.Owner, shown.Name, head, CancellationToken.None);
            }
        }
        catch (GitHubException ex)
        {
            await ShowGitHubFailureAsync(ex, new GitHubFile(repository.Owner, repository.Name, branch ?? repository.DefaultBranch ?? "main", string.Empty), nameof(Strings.GitHub_ListFailed));
            return;
        }
        _sidebar.ShowRepository(shown, branch, branches, GitHubTree.Build(files.Paths), files.Truncated);
        if (!_showSidebar)
        {
            _showSidebar = true;
            ApplySidebar();
            _workspace.Settings.ShowSidebar = true;
            _workspace.SaveSettings();
        }
    }

    /// <summary>Opens a file of the repository in the sidebar, at the branch listed, to edit.</summary>
    internal async Task OpenFromRepositoryAsync(string path)
    {
        if (_sidebar.Repository is not { } repository || _sidebar.Branch is not { } branch)
        {
            return;
        }
        var file = new GitHubFile(repository.Owner, repository.Name, branch, path);
        if (_document.GitHub?.File == file)
        {
            return;
        }
        if (_workspace.FindWindow(file) is { } open)
        {
            open.Activate();
            return;
        }
        // A GitHub file's changes are kept as a draft, so another file can take the window; a document on this computer
        // is saved first, and a new one with text keeps its window.
        if (_document.GitHub is not null)
        {
            _autoSave.Cancel();
            KeepGitHubDraft();
        }
        else if (_document.Path is null && !IsBlank)
        {
            var window = _workspace.NewWindow();
            await window.ListRepositoryAsync(repository, branch);
            await window.OpenFromRepositoryAsync(path);
            return;
        }
        else if (_document.IsDirty && !await SaveAsync())
        {
            return;
        }
        if (await ReadGitHubFileAsync(file) is { } content)
        {
            await ShowGitHubFileAsync(content);
        }
    }

    /// <summary>The document's path as the sidebar lists it: its path in the repository shown, or its path on this computer.</summary>
    private string? SidebarPath(MarkdownDocument document) =>
        document.GitHub?.File is { } file
            && _sidebar.Repository is { } repository
            && string.Equals(repository.FullName, file.FullName, StringComparison.OrdinalIgnoreCase)
            && _sidebar.Branch == file.Branch
            ? file.Path
            : document.Path;
}
