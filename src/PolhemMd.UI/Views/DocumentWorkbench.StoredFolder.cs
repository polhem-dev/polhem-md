using PolhemMd.Folders;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Workspaces;

namespace PolhemMd.Views;

/// <summary>
/// A folder handed over without a path, as a browser hands one over, as the workbench's workspace
/// (polhem-dev/polhem-md#336): listing it, listing it again, and opening its files, which are read and written through
/// the system.
/// </summary>
internal sealed partial class DocumentWorkbench
{
    /// <summary>
    /// Lists the folder in the explorer. A workspace other than the folder is replaced, its tabs closed first; nothing
    /// changes when that is cancelled. With <paramref name="quiet"/>, as when a window is restored, the sidebar stays as
    /// it was, and a folder that cannot be listed is left without a message.
    /// </summary>
    /// <returns>Whether the folder could be listed.</returns>
    internal async Task<bool> ListStoredFolderAsync(IStoredFolder folder, bool quiet = false)
    {
        StoredFolderListing listing;
        try
        {
            listing = await StoredFolderListing.ReadAsync(folder);
        }
        catch (IOException ex)
        {
            if (!quiet)
            {
                await this.ShowMessageAsync(
                    Loc.T(nameof(Strings.Dialog_CannotOpenFolderTitle)),
                    Loc.F(nameof(Strings.Dialog_CannotOpenMessage), folder.Name, ex.Message),
                    Loc.T(nameof(Strings.Action_OK)));
            }
            return false;
        }
        var workspace = new StoredFolderWorkspace(folder) { Files = listing.Files };
        if (!workspace.IsSamePlace(Workspace) && !await CloseWorkspaceTabsAsync())
        {
            return true;
        }
        ShowStoredListing(listing);
        _appSession.RememberWorkspace(workspace);
        if (!quiet)
        {
            ShowPanel(_panel == PanelSearch ? PanelSearch : PanelFiles);
        }
        return true;
    }

    /// <summary>Lists the folder shown again, as Refresh does; a folder that cannot be listed any more is said so.</summary>
    internal async Task RefreshStoredFolderAsync()
    {
        if (_sidebar.Stored is not { } shown)
        {
            return;
        }
        StoredFolderListing listing;
        try
        {
            listing = await StoredFolderListing.ReadAsync(shown.Folder);
        }
        catch (IOException ex)
        {
            await this.ShowMessageAsync(
                Loc.T(nameof(Strings.Dialog_CannotOpenFolderTitle)),
                Loc.F(nameof(Strings.Dialog_CannotOpenMessage), shown.Folder.Name, ex.Message),
                Loc.T(nameof(Strings.Action_OK)));
            return;
        }
        // Another workspace may have opened while the folder was read.
        if (_sidebar.Stored is { } now && string.Equals(now.Folder.Key, listing.Folder.Key, StringComparison.Ordinal))
        {
            ShowStoredListing(listing);
        }
    }

    /// <summary>
    /// Opens a file of the folder in the sidebar: in the preview tab when <paramref name="preview"/> is set, and else in a
    /// tab of its own. A file open in a tab already is shown there instead.
    /// </summary>
    internal async Task OpenFromStoredAsync(string key, bool preview)
    {
        if (_tabs.FirstOrDefault(t => string.Equals(t.Document.Stored?.Key, key, StringComparison.Ordinal)) is { } open)
        {
            if (!preview)
            {
                open.IsPreview = false;
            }
            ShowTab(open);
            return;
        }
        if (_sidebar.Stored?.Files.TryGetValue(key, out var file) == true)
        {
            await OpenInTabAsync(preview, view => view.LoadStoredAsync(file));
        }
    }

    /// <summary>
    /// Opens a folder the settings kept again by its bookmark. One the system no longer gives, or that cannot be listed,
    /// leaves the recent list; with <paramref name="quiet"/>, as when a window is restored, without a message.
    /// </summary>
    private async Task OpenSavedStoredFolderAsync(SavedWorkspace saved, string bookmark, bool quiet)
    {
        // The system cannot tell a folder that is gone from one it cannot reach now, so either way it leaves the list and
        // is picked again.
        if (await StorageItemFolder.OpenAsync(StorageProvider, bookmark, _appSession.PickedFilesWritable, saved.StoredFolderName) is { } folder)
        {
            // A folder that cannot be listed was said so already.
            if (!await ListStoredFolderAsync(folder, quiet))
            {
                _appSession.ForgetWorkspace(saved);
            }
            return;
        }
        _appSession.ForgetWorkspace(saved);
        if (!quiet)
        {
            await this.ShowMessageAsync(
                Loc.T(nameof(Strings.Dialog_CannotOpenFolderTitle)),
                Loc.F(nameof(Strings.Workspace_StoredFolderGone), saved.StoredFolderName ?? string.Empty),
                Loc.T(nameof(Strings.Action_OK)));
        }
    }

    private void ShowStoredListing(StoredFolderListing listing)
    {
        _sidebar.ShowStored(listing);
        HighlightInSidebar(_active.Document);
        UpdateTitle();
    }
}
