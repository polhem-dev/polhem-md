using Avalonia.Controls;
using PolhemMd.Folders;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// A folder handed over without a path in the explorer, as a browser hands one over (polhem-dev/polhem-md#336): its
/// Markdown files and the folders that hold some, read through the system again when Refresh is asked for. New File does
/// not apply, since such a folder is only listed and its files read and written.
/// </summary>
internal sealed partial class FolderSidebar
{
    private StoredFolderListing? _stored;

    /// <summary>A Markdown file in the folder was picked; the argument is its key.</summary>
    public event EventHandler<string>? StoredFileActivated;

    /// <summary>A Markdown file in the folder was picked to open in a tab of its own; the argument is its key.</summary>
    public event EventHandler<string>? StoredFileActivatedInNewTab;

    /// <summary>Refresh was asked for while the sidebar shows such a folder, which is listed again.</summary>
    public event EventHandler? StoredRefreshRequested;

    /// <summary>The folder shown, as last listed, or <see langword="null"/> when the sidebar shows something else.</summary>
    public StoredFolderListing? Stored => _stored;

    /// <summary>Lists a folder handed over without a path. Its files are not watched: Refresh lists them again.</summary>
    public void ShowStored(StoredFolderListing listing)
    {
        _watcher?.Dispose();
        _watcher = null;
        ClearIncluded();
        if (_stored is null || !string.Equals(_stored.Folder.Key, listing.Folder.Key, StringComparison.Ordinal))
        {
            _expanded.Clear();
        }
        _folder = null;
        _drive = null;
        SetRepositoryMode(null, null, [], false);
        _newFile.IsVisible = false;
        _stored = listing;
        _title.Text = listing.Folder.Name;
        _kind.Icon = AppIcons.Folder;
        ToolTip.SetTip(_title, listing.Folder.Name);
        _tree.ItemsSource = listing.Entries;
        _tree.IsVisible = true;
        _empty.IsVisible = false;
        _driveEmpty.IsVisible = false;
        _header.IsVisible = true;
        Highlight(_highlighted);
        FolderChanged?.Invoke(this, EventArgs.Empty);
    }
}
