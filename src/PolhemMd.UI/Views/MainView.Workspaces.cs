using Avalonia.Controls;
using Avalonia.Platform.Storage;
using PolhemMd.Folders;
using PolhemMd.GitHub;
using PolhemMd.GoogleDrive;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Workspaces;

namespace PolhemMd.Views;

/// <summary>
/// Opening workspaces in the single-view UI: a folder on this computer, a GitHub repository or a Google Drive folder,
/// picked anew or from the recent list, each shown on a <see cref="WorkspacePage"/>.
/// </summary>
internal sealed partial class MainView
{
    /// <summary>Asks for a folder on this computer and opens it; where the system cannot pick a folder, says so.</summary>
    internal async Task OpenFolderAsync()
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
        {
            return;
        }
        if (!storage.CanPickFolder)
        {
            // Safari and Firefox cannot hand a folder over (polhem-dev/polhem-md#336).
            await this.ShowMessageAsync(Loc.T(nameof(Strings.Dialog_CannotOpenFolderTitle)), Loc.T(nameof(Strings.Dialog_CannotPickFolder)), Loc.T(nameof(Strings.Action_OK)));
            return;
        }
        var folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = Loc.T(nameof(Strings.MenuItem_OpenFolder)) });
        if (folders.Count == 0)
        {
            return;
        }
        if (await _appSession.PathOfPickedAsync(folders[0]) is { } path)
        {
            await ShowFolderAsync(path);
        }
        else
        {
            // A folder the system hands over without a path, as Android's Storage Access Framework does, is listed through it.
            await ShowStoredFolderAsync(await StorageItemFolder.CreateAsync(folders[0]));
        }
    }

    /// <summary>
    /// Lists a folder handed over without a path and shows it. Returns whether it could be listed; when it could not,
    /// that was said.
    /// </summary>
    internal async Task<bool> ShowStoredFolderAsync(IStoredFolder folder)
    {
        StoredFolderListing listing;
        try
        {
            listing = await StoredFolderListing.ReadAsync(folder);
        }
        catch (IOException ex)
        {
            await this.ShowMessageAsync(
                Loc.T(nameof(Strings.Dialog_CannotOpenFolderTitle)),
                Loc.F(nameof(Strings.Dialog_CannotOpenMessage), folder.Name, ex.Message),
                Loc.T(nameof(Strings.Action_OK)));
            return false;
        }
        await ShowWorkspaceAsync(new WorkspaceListing(new StoredFolderWorkspace(folder) { Files = listing.Files }, listing.Entries), null);
        return true;
    }

    /// <summary>Lists the folder's Markdown files and shows them.</summary>
    internal Task ShowFolderAsync(string folder)
    {
        var full = Path.GetFullPath(folder);
        return ShowWorkspaceAsync(new WorkspaceListing(new FolderWorkspace(full), FolderScanner.Scan(full)), null);
    }

    /// <summary>Shows the repositories GitHub lets the app reach, to pick one to open.</summary>
    internal Task ShowRepositoriesAsync() => _pages.PushAsync(new RepositoryPage(this, _appSession));

    /// <summary>
    /// Lists a branch of the repository, the one listed last or else its default branch, and shows it in place of
    /// <paramref name="replacing"/>, when that page is showing, so going back leaves the picker behind.
    /// </summary>
    /// <returns>Why the repository could not be listed, which was said, or <see langword="null"/>.</returns>
    internal async Task<GitHubFailure?> OpenRepositoryAsync(GitHubRepository repository, Page? replacing, string? branch = null)
    {
        RepositoryListing listing;
        try
        {
            listing = await RepositoryListing.ReadAsync(_appSession.GitHubClient, repository, branch ?? _appSession.LastBranch(repository), CancellationToken.None);
        }
        catch (GitHubException ex)
        {
            await GitHubFailureDialog.ShowAsync(this, _appSession, ex, new GitHubFile(repository.Owner, repository.Name, branch ?? repository.DefaultBranch ?? "main", string.Empty), nameof(Strings.GitHub_ListFailed));
            return ex.Failure;
        }
        var workspace = new RepositoryWorkspace(listing.Repository, listing.Branch);
        await ShowWorkspaceAsync(new WorkspaceListing(workspace, GitHubTree.Build(listing.Paths)), replacing);
        return null;
    }

    /// <summary>
    /// Shows Google's picker for a folder, which also connects Google Drive when it is not connected yet, and opens the
    /// folder picked.
    /// </summary>
    internal async Task OpenDriveFolderAsync()
    {
        const string title = nameof(Strings.MenuItem_OpenDriveFolder);
        if (!_appSession.DriveSession.IsAvailable)
        {
            await this.ShowMessageAsync(Loc.T(title), Loc.T(nameof(Strings.Drive_Unavailable)), Loc.T(nameof(Strings.Action_OK)));
            return;
        }
        var authorization = await _appSession.ConnectDriveAsync(DrivePick.Folder);
        if (authorization.Status == DriveAuthorizationStatus.Failed)
        {
            await this.ShowMessageAsync(Loc.T(title), Loc.F(nameof(Strings.Drive_ConnectFailed), authorization.Error ?? string.Empty), Loc.T(nameof(Strings.Action_OK)));
        }
        else if (authorization is { Status: DriveAuthorizationStatus.Authorized, PickedFileIds: [var folderId, ..] })
        {
            await OpenDriveFolderAsync(folderId);
        }
    }

    /// <summary>Lists what the app may reach of the Drive folder and shows it.</summary>
    /// <returns>Why the folder could not be listed, which was said, or <see langword="null"/>.</returns>
    internal async Task<DriveFailure?> OpenDriveFolderAsync(string folderId)
    {
        DriveListing listing;
        try
        {
            listing = await DriveListing.ReadAsync(_appSession.DriveClient, folderId, CancellationToken.None);
        }
        catch (DriveException ex)
        {
            await DriveFailureDialog.ShowAsync(this, _appSession, ex, nameof(Strings.Drive_ListFailed), nameof(Strings.Drive_FolderNotFoundMessage));
            return ex.Failure;
        }
        var workspace = new DriveWorkspace(listing.Folder.Id, listing.Folder.Name) { Folders = listing.Folders };
        await ShowWorkspaceAsync(new WorkspaceListing(workspace, listing.Entries), null);
        return null;
    }

    /// <summary>
    /// Opens a workspace of the recent list. A folder that is gone, or a repository or a Drive folder that is not found
    /// any more, is said so and taken off the list.
    /// </summary>
    internal async Task OpenRecentWorkspaceAsync(SavedWorkspace workspace)
    {
        if (workspace.DriveFolderId is { } folderId)
        {
            if (await OpenDriveFolderAsync(folderId) == DriveFailure.NotFound)
            {
                _appSession.ForgetWorkspace(workspace);
            }
        }
        else if (workspace.ToRepository() is { } repository)
        {
            if (await OpenRepositoryAsync(repository, null, workspace.Branch) == GitHubFailure.NotFound)
            {
                _appSession.ForgetWorkspace(workspace);
            }
        }
        else if (workspace.StoredFolderBookmark is { } bookmark)
        {
            await OpenRecentStoredFolderAsync(workspace, bookmark);
        }
        else if (_appSession.FindFolder(workspace) is { } folder)
        {
            await ShowFolderAsync(folder);
        }
        else
        {
            _appSession.ForgetWorkspace(workspace);
            await this.ShowMessageAsync(
                Loc.T(nameof(Strings.Dialog_CannotOpenFolderTitle)),
                Loc.F(nameof(Strings.Workspace_FolderGone), workspace.Folder ?? string.Empty),
                Loc.T(nameof(Strings.Action_OK)));
        }
    }

    /// <summary>
    /// Opens a folder handed over without a path again by its bookmark. The system cannot tell a folder that is gone from
    /// one it cannot reach now, so either way it leaves the list and is picked again.
    /// </summary>
    private async Task OpenRecentStoredFolderAsync(SavedWorkspace workspace, string bookmark)
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is { } storage && await StorageItemFolder.OpenAsync(storage, bookmark, name: workspace.StoredFolderName) is { } stored)
        {
            if (!await ShowStoredFolderAsync(stored))
            {
                _appSession.ForgetWorkspace(workspace);
            }
            return;
        }
        _appSession.ForgetWorkspace(workspace);
        await this.ShowMessageAsync(
            Loc.T(nameof(Strings.Dialog_CannotOpenFolderTitle)),
            Loc.F(nameof(Strings.Workspace_StoredFolderGone), workspace.StoredFolderName ?? string.Empty),
            Loc.T(nameof(Strings.Action_OK)));
    }

    /// <summary>
    /// Puts the workspace at the top of the recent list and shows its top folder, in place of <paramref name="replacing"/>
    /// when that page is showing.
    /// </summary>
    private async Task ShowWorkspaceAsync(WorkspaceListing listing, Page? replacing)
    {
        _appSession.RememberWorkspace(listing.Workspace);
        var page = new WorkspacePage(this, listing, listing.Workspace.Name, listing.Entries);
        if (replacing is not null && ReferenceEquals(_pages.CurrentPage, replacing))
        {
            await _pages.ReplaceAsync(page);
        }
        else
        {
            await _pages.PushAsync(page);
        }
    }
}
