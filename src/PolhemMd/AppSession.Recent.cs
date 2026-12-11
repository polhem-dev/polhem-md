using Avalonia.Platform.Storage;
using PolhemMd.Documents;
using PolhemMd.GitHub;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd;

/// <summary>The documents opened lately, which File > Open Recent lists in every window and opens again.</summary>
internal sealed partial class AppSession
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
            recent.Bookmark = Folders.FolderBookmarks.Shared.Create(path);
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
            saved.Bookmark = Folders.FolderBookmarks.Shared.Create(folder);
        }
        RecentWorkspaceList.Add(Settings.RecentWorkspaces, saved);
        SaveSettings();
        RecentDocumentsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The branch last listed of the repository, when it is among the recent workspaces.</summary>
    public string? LastBranch(GitHubRepository repository) =>
        Settings.RecentWorkspaces.Find(w => string.Equals(w.FullName, repository.FullName, StringComparison.OrdinalIgnoreCase))?.Branch;

    /// <summary>
    /// Opens a workspace of the recent list in the window, in place of its own. A folder that is gone, or a Drive folder
    /// Drive no longer has, is said so and taken off the list.
    /// </summary>
    public async Task OpenRecentWorkspaceAsync(SavedWorkspace workspace, DocumentWindow window)
    {
        if (workspace.DriveFolderId is { } folderId)
        {
            // The failure was said already; a folder Drive no longer has goes from the list.
            if (await window.ListDriveFolderAsync(folderId) == GoogleDrive.DriveFailure.NotFound)
            {
                ForgetWorkspace(workspace);
            }
            return;
        }
        if (workspace.Folder is not null && FindFolder(workspace) is null)
        {
            ForgetWorkspace(workspace);
            await MessageDialog.ShowAsync(
                window,
                Loc.T(nameof(Strings.Dialog_CannotOpenTitle)),
                Loc.F(nameof(Strings.Workspace_FolderGone), workspace.Folder),
                Loc.T(nameof(Strings.Action_OK)));
            return;
        }
        await window.OpenSavedWorkspaceAsync(workspace, quiet: false);
    }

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

    private void ForgetRecent(SavedDocument document)
    {
        if (RecentDocumentList.Remove(Settings.RecentDocuments, document))
        {
            SaveSettings();
            RecentDocumentsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Opens a document of the recent list as File > Open does, or shows the tab that has it open. A file that is gone, or
    /// a GitHub file GitHub no longer finds, is said so and taken off the list.
    /// </summary>
    public async Task OpenRecentAsync(RecentDocument recent, DocumentWindow window)
    {
        if (recent.DriveFileId is { } fileId)
        {
            if (!ShowOpenDriveDocument(fileId) && await window.OpenDriveFileAsync(fileId) == GoogleDrive.DriveFailure.NotFound)
            {
                ForgetRecent(recent);
            }
            return;
        }
        if (recent.GitHubFile is { } file)
        {
            if (!ShowOpenDocument(file) && await window.OpenGitHubFileAsync(file) == GitHubFailure.NotFound)
            {
                ForgetRecent(recent);
            }
            return;
        }
        if (recent.Path is { } path)
        {
            await OpenRecentFileAsync(recent, path, window);
            return;
        }
        if (recent.Address is { } address)
        {
            await OpenAddressAsync(address, window);
        }
    }

    private async Task OpenRecentFileAsync(RecentDocument recent, string path, DocumentWindow window)
    {
        // A bookmark gives a sandboxed app its access again, and finds the file where it is now once it moved. A file
        // still where it was keeps its path as written, which may name a folder by a link the bookmark resolves.
        if (recent.Bookmark is { } bookmark && Folders.FolderBookmarks.Shared.Resolve(bookmark, out _) is { } found && !File.Exists(path))
        {
            // The file opens under its new path, which takes the old one's place at the top of the list.
            ForgetRecent(recent);
            path = found;
        }
        if (FindDocument(Path.GetFullPath(path)) is null)
        {
            try
            {
                using var stream = File.OpenRead(path);
            }
            catch (UnauthorizedAccessException) when (FolderAccess.IsSandboxed)
            {
                // The access went with the bookmark, so the user is asked to open the file again, where it is.
                if (await PickToOpenAsync(window, path) is { } picked)
                {
                    await OpenFileAsync(picked, window);
                }
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                ForgetRecent(recent);
                await MessageDialog.ShowAsync(
                    window,
                    Loc.T(nameof(Strings.Dialog_CannotOpenTitle)),
                    Loc.F(nameof(Strings.Dialog_CannotOpenMessage), Path.GetFileName(path), ex.Message),
                    Loc.T(nameof(Strings.Action_OK)));
                return;
            }
        }
        await OpenFileAsync(path, window);
    }

    private static async Task<string?> PickToOpenAsync(DocumentWindow window, string path)
    {
        var folder = Path.GetDirectoryName(path) is { } directory ? await window.StorageProvider.TryGetFolderFromPathAsync(directory) : null;
        var files = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Loc.T(nameof(Strings.Picker_Open)),
            SuggestedStartLocation = folder,
            SuggestedFileName = Path.GetFileName(path),
            FileTypeFilter = [DocumentView.MarkdownFiles, FilePickerFileTypes.All],
        });
        return files is [var file, ..] ? file.TryGetLocalPath() : null;
    }
}
