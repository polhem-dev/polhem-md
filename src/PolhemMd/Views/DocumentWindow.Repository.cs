using PolhemMd.Documents;
using PolhemMd.GitHub;
using PolhemMd.Localization;
using PolhemMd.Settings;

namespace PolhemMd.Views;

/// <summary>
/// A GitHub repository in the sidebar, opened as a folder is: its Markdown files listed by branch, each opening to edit
/// and submit. The GitHub panel lists the repositories the app is installed on to pick from.
/// </summary>
internal sealed partial class DocumentWindow
{
    /// <summary>Shows the GitHub panel, where the user picks a repository to open.</summary>
    public void OpenGitHubRepository() => ShowPanel(PanelGitHub);

    /// <summary>Lists the Markdown files of a branch of the repository, its default branch when none is given, in the sidebar.</summary>
    internal async Task ListRepositoryAsync(GitHubRepository repository, string? branch)
    {
        var client = _workspace.GitHubClient;
        GitHubRepository shown;
        IReadOnlyList<string> branches;
        (IReadOnlyList<string> Paths, bool Truncated) files;
        try
        {
            using (_active.ShowGitHubProgress(Loc.F(nameof(Strings.GitHub_Listing), repository.FullName)))
            {
                shown = repository.DefaultBranch is null ? await client.RepositoryAsync(repository.Owner, repository.Name, CancellationToken.None) : repository;
                branch ??= shown.DefaultBranch ?? "main";
                branches = await client.BranchesAsync(shown.Owner, shown.Name, CancellationToken.None);
                if (!branches.Contains(branch, StringComparer.Ordinal) && branches.Count > 0)
                {
                    // A branch remembered from before may be gone since.
                    branch = shown.DefaultBranch is { } fallback && branches.Contains(fallback, StringComparer.Ordinal) ? fallback : branches[0];
                }
                var head = await client.BranchHeadAsync(shown.Owner, shown.Name, branch, CancellationToken.None);
                files = await client.MarkdownPathsAsync(shown.Owner, shown.Name, head, CancellationToken.None);
            }
        }
        catch (GitHubException ex)
        {
            await GitHubFailureDialog.ShowAsync(this, _workspace, ex, new GitHubFile(repository.Owner, repository.Name, branch ?? repository.DefaultBranch ?? "main", string.Empty), nameof(Strings.GitHub_ListFailed));
            return;
        }
        _gitHubPanel.ShowRepository(shown, branch, branches, GitHubTree.Build(files.Paths), files.Truncated);
        _workspace.Settings.LastGitHubRepository = shown.FullName;
        _workspace.Settings.LastGitHubBranch = branch;
        _workspace.SaveSettings();
        HighlightInSidebar(_active.Document);
        if (_panel != PanelGitHub || !_showSidebar)
        {
            ShowPanel(PanelGitHub);
        }
    }

    /// <summary>
    /// Opens a file of the repository in the sidebar, at the branch listed, to edit: in the tab shown, or in a new one
    /// when <paramref name="inNewTab"/> is set. A file open in any tab of any window is shown there instead.
    /// </summary>
    internal async Task OpenFromRepositoryAsync(string path, bool inNewTab = false)
    {
        if (_gitHubPanel.Tree.Repository is not { } repository || _gitHubPanel.Tree.Branch is not { } branch)
        {
            return;
        }
        var file = new GitHubFile(repository.Owner, repository.Name, branch, path);
        if (_active.Document.GitHub?.File == file)
        {
            return;
        }
        if (_workspace.ShowOpenDocument(file))
        {
            return;
        }
        inNewTab &= _mode == PolhemMd.Settings.DocumentMode.Edit;
        // A GitHub file's changes are kept as a draft, so another file can take the tab; a document on this computer
        // is saved first, and a new one with text keeps its tab.
        if (inNewTab || (_active.DocumentPath is null && _active.Document.GitHub is null && !_active.IsBlank))
        {
            var added = !_active.IsBlank;
            var view = added ? NewTab() : _active;
            await view.OpenGitHubFileAsync(file);
            if (added && view.IsBlank && _tabs.Contains(view))
            {
                await CloseTabAsync(view);
            }
            return;
        }
        if (_active.Document.GitHub is not null)
        {
            _active.KeepGitHubDraftNow();
        }
        else if (_active.Document.IsDirty && !await _active.SaveAsync())
        {
            return;
        }
        await _active.OpenGitHubFileAsync(file);
    }

    /// <summary>
    /// Opens a GitHub file from outside the sidebar, as File > Open Recent does: in the tab shown while it holds only a
    /// new, untouched document, and else in a new tab, which closes again when the file cannot be read.
    /// </summary>
    /// <returns>Why the file could not be read, or <see langword="null"/> once it shows.</returns>
    internal async Task<GitHubFailure?> OpenGitHubFileAsync(GitHubFile file)
    {
        var added = !_active.IsBlank;
        var view = added ? NewTab() : _active;
        var failure = await view.OpenGitHubFileAsync(file);
        if (added && view.IsBlank && _tabs.Contains(view))
        {
            await CloseTabAsync(view);
        }
        return failure;
    }

    /// <summary>Whether the GitHub file is on the default branch of its repository, as far as the GitHub panel knows it.</summary>
    private bool IsOnDefaultBranch(GitHubFile file) =>
        _gitHubPanel.Tree.Repository is { DefaultBranch: { } branch } repository
            && string.Equals(repository.Owner, file.Owner, StringComparison.OrdinalIgnoreCase)
            && string.Equals(repository.Name, file.Repository, StringComparison.OrdinalIgnoreCase)
            && string.Equals(branch, file.Branch, StringComparison.Ordinal);

    /// <summary>
    /// Selects the document in the sidebar that lists it: a file on this computer among the folder's files, a GitHub file
    /// among the files of the repository and branch shown.
    /// </summary>
    internal void HighlightInSidebar(MarkdownDocument document)
    {
        _sidebar.Highlight(document.Path);
        var tree = _gitHubPanel.Tree;
        _gitHubPanel.Tree.Highlight(
            document.GitHub?.File is { } file
                && tree.Repository is { } repository
                && string.Equals(repository.FullName, file.FullName, StringComparison.OrdinalIgnoreCase)
                && tree.Branch == file.Branch
                ? file.Path
                : null);
    }
}
