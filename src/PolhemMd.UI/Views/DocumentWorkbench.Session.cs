using PolhemMd.Settings;

namespace PolhemMd.Views;

/// <summary>Keeping the workbench's tabs when the app quits, and opening them again in the next run.</summary>
internal sealed partial class DocumentWorkbench
{
    /// <summary>
    /// The workbench's mode, its workspace, and the tabs that have a document to open again: a file, a GitHub or Google
    /// Drive file, or a web address. A new document never saved has none. Returns <see langword="null"/> when there is
    /// neither a workspace nor a tab with one.
    /// </summary>
    internal SavedWindow? Save()
    {
        var saved = new SavedWindow { Mode = _mode, Workspace = SavedWorkspace.From(Workspace) };
        foreach (var tab in _tabs)
        {
            var savedTab = new SavedTab { SplitPreview = tab.SplitPreview, Preview = tab.IsPreview };
            if (!savedTab.TrySetPlace(tab.Document))
            {
                continue;
            }
            if (savedTab.Path is { } path)
            {
                savedTab.Bookmark = _appSession.Bookmarks.Create(path);
            }
            if (tab == _active)
            {
                saved.ActiveTab = saved.Tabs.Count;
            }
            saved.Tabs.Add(savedTab);
        }
        if (saved.Workspace?.Folder is { } folder)
        {
            saved.Workspace.Bookmark = _appSession.Bookmarks.Create(folder);
        }
        return saved.Tabs.Count == 0 && saved.Workspace is null ? null : saved;
    }

    /// <summary>
    /// Opens the saved workspace and tabs again, the tabs in their order, and shows the one that was shown. A workspace or
    /// document that can no longer be read, such as a file since deleted or a web page while offline, is left out
    /// without a message.
    /// </summary>
    internal async Task RestoreAsync(SavedWindow saved)
    {
        // The documents were opened in an earlier run, and are in the recent list as they were then.
        _restoring = true;
        try
        {
            if (saved.Workspace is { } workspace)
            {
                await OpenSavedWorkspaceAsync(workspace, quiet: true);
            }
            await RestoreTabsAsync(saved);
        }
        finally
        {
            _restoring = false;
        }
    }

    // Set while the saved tabs open again, which File > Open Recent does not list as opened anew.
    private bool _restoring;

    /// <summary>Reads the tab's document again into <paramref name="view"/>, which stays blank when it cannot be.</summary>
    private async Task LoadSavedTabAsync(DocumentView view, SavedTab savedTab)
    {
        if (savedTab.GitHubFile is { } file)
        {
            await view.OpenGitHubFileAsync(file, quiet: true);
        }
        else if (savedTab.DriveFileId is { } fileId)
        {
            await view.OpenDriveFileAsync(fileId, quiet: true);
        }
        else if (savedTab.Path is { } path && FindSavedFile(path, savedTab.Bookmark) is { } found)
        {
            await view.LoadFileAsync(found);
        }
        else if (savedTab.Path is null && savedTab.Address is { } address)
        {
            await view.LoadAddressAsync(address, quiet: true);
        }
    }

    /// <summary>
    /// The saved file where it is now, or <see langword="null"/> when it is gone. Its bookmark gives a sandboxed app its
    /// access again, as a file opened by itself is not in a folder the app may read, and finds the file once it moved.
    /// </summary>
    private string? FindSavedFile(string path, string? bookmark)
    {
        var found = bookmark is null ? null : _appSession.Bookmarks.Resolve(bookmark, out _);
        if (File.Exists(path))
        {
            return path;
        }
        return found is not null && File.Exists(found) ? found : null;
    }

    private async Task RestoreTabsAsync(SavedWindow saved)
    {
        DocumentView? shown = null;
        for (var i = 0; i < saved.Tabs.Count; i++)
        {
            var savedTab = saved.Tabs[i];
            var view = _active.IsBlank ? _active : NewTab();
            view.RestoreSplitPreview(savedTab.SplitPreview);
            await LoadSavedTabAsync(view, savedTab);
            view.IsPreview = savedTab.Preview && !view.IsBlank;
            if (!view.IsBlank && i == saved.ActiveTab)
            {
                shown = view;
            }
        }
        // A tab whose document could not be read again holds nothing, so it goes, unless it is the only tab left.
        foreach (var blank in _tabs.Where(t => t.IsBlank).ToList())
        {
            if (_tabs.Count > 1)
            {
                await CloseTabAsync(blank);
            }
        }
        SetMode(saved.Mode, remember: false);
        ShowTab(shown is not null && _tabs.Contains(shown) ? shown : _active);
    }
}
