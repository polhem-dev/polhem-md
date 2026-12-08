using PolhemMd.Documents;
using PolhemMd.GoogleDrive;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Workspaces;

namespace PolhemMd.Views;

/// <summary>
/// A folder on Google Drive as the window's workspace (polhem-dev/polhem-md#159): picking one or making one, listing
/// what the app may reach of it, importing the files already in it, and creating and opening its files.
/// </summary>
/// <remarks>
/// IMPORTANT: as for Drive files, the browser opens only for a command the user gave. Listing the folder again, as when
/// the window gets the focus back or a window is restored, never asks for an authorization.
/// </remarks>
internal sealed partial class DocumentWindow
{
    /// <summary>
    /// The least time between two listings of the Drive folder that the window getting the focus back starts, so coming
    /// back from a dialog or the browser does not list it again each time.
    /// </summary>
    internal TimeSpan DriveRefreshInterval { get; set; } = TimeSpan.FromSeconds(10);

    private DateTimeOffset _driveListedAt;
    private bool _listingDrive;

    /// <summary>The listing of the Drive folder that Refresh or the focus started, running or last run; for tests.</summary>
    internal Task DriveRefresh { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Shows Google's picker in the browser for a folder, which also connects Google Drive when it is not connected yet,
    /// and opens the folder picked as the window's workspace.
    /// </summary>
    public async Task OpenDriveFolderAsync()
    {
        if (await PickFromDriveAsync(DrivePick.Folder, nameof(Strings.MenuItem_OpenDriveFolder)) is { Status: DriveAuthorizationStatus.Authorized, PickedFileIds: [var folderId, ..] })
        {
            await ListDriveFolderAsync(folderId);
        }
    }

    /// <summary>
    /// Makes a folder on Google Drive and opens it as the window's workspace: Google's picker asks where, and cancelling
    /// it puts the folder at the root of My Drive; then the folder's name is asked.
    /// </summary>
    public async Task NewDriveFolderAsync()
    {
        const string title = nameof(Strings.MenuItem_NewDriveFolder);
        if (await PickFromDriveAsync(DrivePick.Folder, title) is not { Status: not DriveAuthorizationStatus.Failed } authorization)
        {
            return;
        }
        if (authorization.Status == DriveAuthorizationStatus.Cancelled && await _appSession.DriveSession.ConnectionAsync() != DriveConnection.Connected)
        {
            // Cancelled before the app was connected: there is no account to make the folder in.
            return;
        }
        var parent = authorization.PickedFileIds.Count > 0 ? authorization.PickedFileIds[0] : null;
        if (await NameDialog.ShowAsync(this, title, parent is null ? nameof(Strings.Drive_NewFolderAtRoot) : nameof(Strings.Drive_NewFolderHint), nameof(Strings.Action_Create), nameof(Strings.Drive_FolderNameEmpty)) is not { } name)
        {
            return;
        }
        DriveFolder folder;
        try
        {
            using (_active.ShowGitHubProgress(Loc.T(nameof(Strings.Drive_CreatingFolder))))
            {
                folder = await _appSession.DriveClient.CreateFolderAsync(name, parent, CancellationToken.None);
            }
        }
        catch (DriveException ex)
        {
            await DriveFailureDialog.ShowAsync(this, _appSession, ex, title, nameof(Strings.Drive_FolderNotFoundMessage));
            return;
        }
        await ListDriveFolderAsync(folder.Id);
    }

    /// <summary>
    /// Lists what the app may reach of the Drive folder in the explorer. A workspace other than the folder is replaced,
    /// its tabs closed first; nothing changes when that is cancelled. With <paramref name="quiet"/>, as when a window is
    /// restored, the sidebar stays as it was, and a folder that cannot be listed is left without a message.
    /// </summary>
    /// <returns>Why the folder could not be listed, or <see langword="null"/>.</returns>
    internal async Task<DriveFailure?> ListDriveFolderAsync(string folderId, bool quiet = false)
    {
        DriveListing listing;
        try
        {
            using (_active.ShowGitHubProgress(Loc.T(nameof(Strings.Drive_Listing))))
            {
                listing = await GoogleDrive.DriveListing.ReadAsync(_appSession.DriveClient, folderId, CancellationToken.None);
            }
        }
        catch (DriveException ex)
        {
            if (!quiet)
            {
                await DriveFailureDialog.ShowAsync(this, _appSession, ex, nameof(Strings.Drive_ListFailed), nameof(Strings.Drive_FolderNotFoundMessage));
            }
            return ex.Failure;
        }
        if (!new DriveWorkspace(listing.Folder.Id, listing.Folder.Name).IsSamePlace(Workspace) && !await CloseWorkspaceTabsAsync())
        {
            return null;
        }
        ShowDriveListing(listing);
        _appSession.RememberWorkspace(Workspace!);
        if (!quiet && (_panel != PanelFiles || !_showSidebar))
        {
            ShowPanel(PanelFiles);
        }
        return null;
    }

    /// <summary>
    /// Lists the Drive folder shown again, as Refresh does, or, with <paramref name="quiet"/>, as the window getting the
    /// focus back does: then not sooner than <see cref="DriveRefreshInterval"/> after the last listing, and a failure
    /// leaves the list as it was without a message. Without <paramref name="quiet"/>, a listing already running, which may
    /// have started before a change the caller made, is followed by another.
    /// </summary>
    internal Task RefreshDriveFolderAsync(bool quiet)
    {
        if (!quiet && _listingDrive)
        {
            DriveRefresh = AfterAsync(DriveRefresh);
            return DriveRefresh;
        }
        if (_sidebar.Drive is not { } shown || _listingDrive || (quiet && DateTimeOffset.UtcNow - _driveListedAt < DriveRefreshInterval))
        {
            return DriveRefresh;
        }
        DriveRefresh = RunAsync();
        return DriveRefresh;

        async Task RunAsync()
        {
            _listingDrive = true;
            try
            {
                var listing = await GoogleDrive.DriveListing.ReadAsync(_appSession.DriveClient, shown.Folder.Id, CancellationToken.None);
                // Another workspace may have opened while the folder was read.
                if (_sidebar.Drive?.Folder.Id == listing.Folder.Id)
                {
                    ShowDriveListing(listing);
                }
            }
            catch (DriveException) when (quiet)
            {
                // Offline, or the connection needs the user: the list stays as it was, and the next refresh tries again.
            }
            catch (DriveException ex)
            {
                await DriveFailureDialog.ShowAsync(this, _appSession, ex, nameof(Strings.Drive_ListFailed), nameof(Strings.Drive_FolderNotFoundMessage));
            }
            finally
            {
                _listingDrive = false;
            }
        }

        async Task AfterAsync(Task running)
        {
            await running;
            await RefreshDriveFolderAsync(quiet: false);
        }
    }

    /// <summary>
    /// Imports files of the Drive folder that the app cannot see yet: Google's picker lets the user pick files and folders,
    /// which the app may reach from then on. The picker cannot be opened in the folder, so what was picked elsewhere is
    /// said so, and the Markdown files among it open in tabs of their own.
    /// </summary>
    public async Task ImportDriveFilesAsync()
    {
        const string title = nameof(Strings.Sidebar_ImportDriveFiles);
        if (_sidebar.Drive is not { } shown
            || await PickFromDriveAsync(DrivePick.FilesAndFolders, title) is not { Status: DriveAuthorizationStatus.Authorized, PickedFileIds: { Count: > 0 } picked })
        {
            return;
        }
        DriveListing listing;
        try
        {
            using (_active.ShowGitHubProgress(Loc.T(nameof(Strings.Drive_Listing))))
            {
                listing = await GoogleDrive.DriveListing.ReadAsync(_appSession.DriveClient, shown.Folder.Id, CancellationToken.None);
            }
        }
        catch (DriveException ex)
        {
            await DriveFailureDialog.ShowAsync(this, _appSession, ex, nameof(Strings.Drive_ListFailed), nameof(Strings.Drive_FolderNotFoundMessage));
            return;
        }
        if (_sidebar.Drive?.Folder.Id != listing.Folder.Id)
        {
            return;
        }
        ShowDriveListing(listing);
        var outside = picked.Where(id => !listing.Files.ContainsKey(id) && !listing.Folders.Contains(id)).Distinct(StringComparer.Ordinal).ToList();
        if (outside.Count == 0)
        {
            return;
        }
        var files = new List<string>();
        foreach (var id in outside)
        {
            try
            {
                await _appSession.DriveClient.FileAsync(id, CancellationToken.None);
                files.Add(id);
            }
            catch (DriveException)
            {
                // A folder, or an item gone since: it has nothing to open, and is counted in the message below.
            }
        }
        foreach (var id in (_mode == DocumentMode.Read ? files.Take(1) : files).Where(id => !_appSession.ShowOpenDriveDocument(id)))
        {
            await OpenDriveFileAsync(id);
        }
        await MessageDialog.ShowAsync(this, Loc.T(title), Loc.F(nameof(Strings.Drive_ImportedOutside), outside.Count, listing.Folder.Name), Loc.T(nameof(Strings.Action_OK)));
    }

    /// <summary>
    /// Opens a file of the Drive folder in the sidebar: in the preview tab when <paramref name="preview"/> is set, and else
    /// in a tab of its own. A file open in any tab of any window is shown there instead.
    /// </summary>
    internal async Task OpenFromDriveAsync(string fileId, bool preview)
    {
        if (_appSession.FindDriveDocument(fileId) is { } open)
        {
            if (!preview)
            {
                open.IsPreview = false;
            }
            _appSession.ShowOpenDriveDocument(fileId);
            return;
        }
        await OpenInTabAsync(preview, view => view.OpenDriveFileAsync(fileId));
    }

    /// <summary>
    /// Creates an empty Markdown file in the Drive folder shown, as New File in the explorer does, and opens it to write
    /// in. Returns what went wrong, or <see langword="null"/> once the file is made.
    /// </summary>
    private async Task<string?> CreateDriveFileAsync(string name)
    {
        if (_sidebar.Drive is not { } shown)
        {
            return null;
        }
        DriveFile file;
        try
        {
            file = await _appSession.DriveClient.CreateFileAsync(shown.Folder.Id, name, DriveApp.MarkdownMimeType, [], CancellationToken.None);
        }
        catch (DriveException ex)
        {
            return ex.Failure == DriveFailure.ReconnectNeeded ? Loc.T(nameof(Strings.Drive_StatusReconnect)) : ex.Message;
        }
        await RefreshDriveFolderAsync(quiet: false);
        await OpenFromDriveAsync(file.Id, preview: false);
        if (_active.Document.Drive?.File.Id == file.Id)
        {
            // A new file is made to write in, so the editor shows beside the preview when only the preview did.
            _active.ShowEditor();
            _active.FocusEditor();
        }
        return null;
    }

    /// <summary>
    /// Shows Google's picker in the browser, which also connects Google Drive when it is not connected yet, with a note
    /// in the window while the user is there. Says so when this build cannot connect or the authorization failed.
    /// </summary>
    /// <returns>How the authorization ended, or <see langword="null"/> when this build cannot connect.</returns>
    private async Task<DriveAuthorization?> PickFromDriveAsync(DrivePick pick, string titleKey)
    {
        if (!_appSession.DriveSession.IsAvailable)
        {
            await MessageDialog.ShowAsync(this, Loc.T(titleKey), Loc.T(nameof(Strings.Drive_Unavailable)), Loc.T(nameof(Strings.Action_OK)));
            return null;
        }
        DriveAuthorization authorization;
        using (_active.ShowGitHubProgress(Loc.T(nameof(Strings.Drive_WaitingForBrowser))))
        {
            authorization = await _appSession.ConnectDriveAsync(pick);
        }
        if (authorization.Status == DriveAuthorizationStatus.Failed)
        {
            await MessageDialog.ShowAsync(this, Loc.T(titleKey), Loc.F(nameof(Strings.Drive_ConnectFailed), authorization.Error ?? string.Empty), Loc.T(nameof(Strings.Action_OK)));
        }
        return authorization;
    }

    private void ShowDriveListing(DriveListing listing)
    {
        _driveListedAt = DateTimeOffset.UtcNow;
        _sidebar.ShowDrive(listing);
        HighlightInSidebar(_active.Document);
        UpdateTitle();
    }
}
