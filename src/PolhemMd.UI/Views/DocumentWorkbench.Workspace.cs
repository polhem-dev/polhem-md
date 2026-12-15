using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Theme;
using PolhemMd.Workspaces;

namespace PolhemMd.Views;

/// <summary>
/// The workbench's workspace, a folder, a Drive folder or a GitHub repository shown in the explorer (polhem-dev/polhem-md#135): opening one
/// in place of another, closing it, and naming it in the status bar and the host's title.
/// </summary>
internal sealed partial class DocumentWorkbench
{
    private Button _folderPlace = null!;
    private TextBlock _folderPlaceText = null!;

    /// <summary>The workspace the explorer shows, or <see langword="null"/> while the workbench has none.</summary>
    internal Workspace? Workspace => _sidebar.Workspace;

    /// <summary>What the status bar says of the folder open as the workspace; for tests.</summary>
    internal string? FolderPlaceText => _folderPlace.IsVisible ? _folderPlaceText.Text : null;

    /// <summary>
    /// Opens the folder as the workbench's workspace. Another workspace open before is replaced, its tabs closed first; the
    /// same folder is only shown again. With <paramref name="reveal"/> the explorer shows, unless the search panel does.
    /// </summary>
    /// <returns>Whether the folder is the workspace now, which it is not when closing a tab of the one before was cancelled.</returns>
    internal async Task<bool> OpenFolderWorkspaceAsync(string folder, bool reveal = true)
    {
        var workspace = new FolderWorkspace(Path.GetFullPath(folder));
        if (!workspace.IsSamePlace(Workspace))
        {
            if (!await CloseWorkspaceTabsAsync())
            {
                return false;
            }
            _sidebar.ShowFolder(folder);
            _appSession.RememberWorkspace(workspace);
        }
        if (reveal)
        {
            // Opened from the search panel, the folder is searched there.
            ShowPanel(_panel == PanelSearch ? PanelSearch : PanelFiles);
        }
        return true;
    }

    /// <summary>
    /// Opens a workspace the settings kept, from the recent list or from the last run: a folder where it is now, found
    /// through its bookmark, a folder handed over without a path by its bookmark, a Drive folder by its ID, or a repository
    /// at the branch last listed. With
    /// <paramref name="quiet"/>, as when a window is restored, the sidebar stays as it was, and a folder that is gone or a
    /// Drive folder or repository that cannot be listed is left closed without a message.
    /// </summary>
    internal async Task OpenSavedWorkspaceAsync(SavedWorkspace saved, bool quiet)
    {
        if (saved.DriveFolderId is { } folderId)
        {
            await ListDriveFolderAsync(folderId, quiet);
        }
        else if (saved.StoredFolderBookmark is { } bookmark)
        {
            await OpenSavedStoredFolderAsync(saved, bookmark, quiet);
        }
        else if (saved.ToRepository() is { } repository)
        {
            await ListRepositoryAsync(repository, saved.Branch, quiet);
        }
        else if (AppSession.FindFolder(saved) is { } folder)
        {
            if (!FilePaths.AreEqual(folder, saved.Folder!))
            {
                // The bookmark found the folder elsewhere, moved or by its real path, which it is listed by from now on.
                _appSession.ForgetWorkspace(saved);
            }
            await OpenFolderWorkspaceAsync(folder, reveal: !quiet);
        }
    }

    /// <summary>
    /// Opens a workspace of the recent list in the workbench, in place of its own. A folder that is gone, or a Drive folder
    /// Drive no longer has, is said so and taken off the list.
    /// </summary>
    internal async Task OpenRecentWorkspaceAsync(SavedWorkspace workspace)
    {
        if (workspace.DriveFolderId is { } folderId)
        {
            // The failure was said already; a folder Drive no longer has goes from the list.
            if (await ListDriveFolderAsync(folderId) == GoogleDrive.DriveFailure.NotFound)
            {
                _appSession.ForgetWorkspace(workspace);
            }
            return;
        }
        if (workspace.Folder is not null && _appSession.FindFolder(workspace) is null)
        {
            _appSession.ForgetWorkspace(workspace);
            await this.ShowMessageAsync(
                Loc.T(nameof(Strings.Dialog_CannotOpenFolderTitle)),
                Loc.F(nameof(Strings.Workspace_FolderGone), workspace.Folder),
                Loc.T(nameof(Strings.Action_OK)));
            return;
        }
        await OpenSavedWorkspaceAsync(workspace, quiet: false);
    }

    /// <summary>
    /// Closes the workbench's workspace: its tabs close, asking about their changes first as closing each would, and the
    /// explorer offers to open another. The tabs of documents from elsewhere stay.
    /// </summary>
    /// <returns>Whether the workspace closed, which it did not when closing a tab was cancelled.</returns>
    public async Task<bool> CloseWorkspaceAsync()
    {
        if (Workspace is null)
        {
            return true;
        }
        if (!await CloseWorkspaceTabsAsync())
        {
            return false;
        }
        _sidebar.Close();
        UpdateTitle();
        return true;
    }

    /// <summary>
    /// Closes the tabs of the workspace's files, first asking about the changes of every one that has some; when any of
    /// those is cancelled, no tab closes.
    /// </summary>
    private async Task<bool> CloseWorkspaceTabsAsync()
    {
        if (Workspace is not { } workspace)
        {
            return true;
        }
        var inside = _tabs.Where(t => workspace.Contains(t.Document)).ToList();
        foreach (var tab in inside.Where(t => t.HasChangesToAskAbout()))
        {
            ShowTab(tab);
            if (!await tab.ConfirmCloseAsync())
            {
                return false;
            }
        }
        foreach (var tab in inside)
        {
            RemoveTab(tab);
        }
        return true;
    }

    /// <summary>Called once the explorer shows another workspace, or its files changed.</summary>
    private void OnWorkspaceShown()
    {
        // The tabs marked as being on another branch depend on the workspace.
        _tabBar.Show(_tabs, _active, Workspace);
        UpdateTitle();
    }

    /// <summary>Creates the status bar's name of the folder open as the workspace, which shows it in the file manager when clicked.</summary>
    private void CreateFolderPlace()
    {
        _folderPlaceText = AppTheme.Secondary(new TextBlock { FontSize = 11, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 240 });
        var glyph = AppTheme.Bind(new IconGlyph(AppIcons.Folder, 12) { VerticalAlignment = VerticalAlignment.Center }, TextElement.ForegroundProperty, AppTheme.SecondaryText);
        _folderPlace = new Button
        {
            IsVisible = false,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(AppTheme.Space1, 0),
            Margin = new Thickness(-AppTheme.Space1, 0, AppTheme.Space3, 0),
            VerticalAlignment = VerticalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = AppTheme.Space1, Children = { glyph, _folderPlaceText } },
        };
        _folderPlace.Click += (_, _) =>
        {
            if (Workspace is FolderWorkspace { Folder: var folder } && Directory.Exists(folder))
            {
                _ = Launcher.LaunchUriAsync(new Uri(folder));
            }
        };
    }

    /// <summary>Shows the folder open as the workspace in the status bar, with its full path as its tip.</summary>
    private void UpdateFolderPlace()
    {
        var folder = Workspace as FolderWorkspace;
        _folderPlace.IsVisible = folder is not null;
        _folderPlaceText.Text = folder?.Name;
        ToolTip.SetTip(_folderPlace, folder is null ? null : Loc.F(nameof(Strings.Workspace_ShowFolder), folder.Folder));
    }
}
