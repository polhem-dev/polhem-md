using PolhemMd.Documents;
using PolhemMd.GitHub;
using PolhemMd.Settings;

namespace PolhemMd;

internal abstract partial class AppState
{
    /// <summary>
    /// Raised when the list of recent documents or recent workspaces changes; every window's Open Recent menu and welcome
    /// page follow it.
    /// </summary>
    public event EventHandler? RecentDocumentsChanged;

    /// <summary>
    /// Puts the document at the top of the recent list, as it was just opened or saved under a new name. A new document
    /// never saved has no place to open again, and is not listed.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="onDefaultBranch">Whether a GitHub file is on its repository's default branch.</param>
    public void RememberRecent(MarkdownDocument document, bool onDefaultBranch = false)
    {
        var recent = new RecentDocument();
        if (!recent.TrySetPlace(document))
        {
            return;
        }
        if (recent.Path is { } path)
        {
            recent.Bookmark = Bookmarks.Create(path);
        }
        recent.OnDefaultBranch = recent.GitHubFile is not null && onDefaultBranch;
        recent.Title = MarkdownDocument.TitleOf(document.Saved.Text);
        RecentDocumentList.Add(Settings.RecentDocuments, recent);
        SaveSettings();
        RecentDocumentsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Takes the front matter title of the document's text as last saved into its entry in the recent list, when it is
    /// listed and the title changed.
    /// </summary>
    public void UpdateRecentTitle(MarkdownDocument document)
    {
        var place = new RecentDocument();
        if (!place.TrySetPlace(document) || Settings.RecentDocuments.Find(d => d.IsSamePlace(place)) is not { } recent)
        {
            return;
        }
        var title = MarkdownDocument.TitleOf(document.Saved.Text);
        if (!string.Equals(title, recent.Title, StringComparison.Ordinal))
        {
            recent.Title = title;
            SaveSettings();
            RecentDocumentsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Puts the workspace at the top of the recent workspaces, as it was just opened, with the branch listed for a
    /// repository.
    /// </summary>
    public void RememberWorkspace(Workspaces.Workspace workspace)
    {
        if (SavedWorkspace.From(workspace) is not { } saved)
        {
            return;
        }
        if (saved.Folder is { } folder)
        {
            saved.Bookmark = Bookmarks.Create(folder);
        }
        RecentWorkspaceList.Add(Settings.RecentWorkspaces, saved);
        SaveSettings();
        RecentDocumentsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The branch last listed of the repository, when it is among the recent workspaces.</summary>
    public string? LastBranch(GitHubRepository repository) =>
        Settings.RecentWorkspaces.Find(w => string.Equals(w.FullName, repository.FullName, StringComparison.OrdinalIgnoreCase))?.Branch;

    /// <summary>Takes the workspace off the recent list.</summary>
    internal void ForgetWorkspace(SavedWorkspace workspace)
    {
        if (RecentWorkspaceList.Remove(Settings.RecentWorkspaces, workspace))
        {
            SaveSettings();
            RecentDocumentsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Empties the recent lists, as Clear Menu does.</summary>
    public void ClearRecent()
    {
        Settings.RecentDocuments.Clear();
        Settings.RecentWorkspaces.Clear();
        SaveSettings();
        RecentDocumentsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Where a recent file is now. Its bookmark gives the app its access to the file again where the system asks for
    /// that, and finds the file once it moved, which then takes the old entry's place in the list. A file still where
    /// it was keeps its path as written.
    /// </summary>
    internal string FindFile(RecentDocument recent)
    {
        var path = recent.Path ?? throw new ArgumentException("The recent document is no file.", nameof(recent));
        if (recent.Bookmark is { } bookmark && Bookmarks.Resolve(bookmark, out _) is { } found && !File.Exists(path))
        {
            ForgetRecent(recent);
            return found;
        }
        return path;
    }

    /// <summary>Takes the document off the recent list, as when it is gone.</summary>
    internal void ForgetRecent(SavedDocument document)
    {
        if (RecentDocumentList.Remove(Settings.RecentDocuments, document))
        {
            SaveSettings();
            RecentDocumentsChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
