using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.GoogleDrive;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// A folder on Google Drive in the explorer: the Markdown files and subfolders the app may reach, read again when asked,
/// and Import Existing Files, since picking the folder does not let the app see the files already in it
/// (polhem-dev/polhem-md#157).
/// </summary>
internal sealed partial class FolderSidebar
{
    private readonly IconButton _import;
    private readonly Control _driveEmpty;
    private DriveListing? _drive;

    /// <summary>A Markdown file in the Drive folder was picked; the argument is its Drive ID.</summary>
    public event EventHandler<string>? DriveFileActivated;

    /// <summary>A Markdown file in the Drive folder was picked to open in a tab of its own; the argument is its Drive ID.</summary>
    public event EventHandler<string>? DriveFileActivatedInNewTab;

    /// <summary>Refresh was asked for while the sidebar shows a Drive folder, whose files are read again from Drive.</summary>
    public event EventHandler? DriveRefreshRequested;

    /// <summary>Import Existing Files was asked for, to pick files of the Drive folder that the app cannot see yet.</summary>
    public event EventHandler? DriveImportRequested;

    /// <summary>The Drive folder shown, as last read, or <see langword="null"/> when the sidebar shows something else.</summary>
    public DriveListing? Drive => _drive;

    /// <summary>
    /// Lists what the app may reach of a Drive folder. Its files are not watched: Refresh, or the window getting the focus
    /// back, reads them again. An empty folder explains why the files already in it do not show, and offers to import
    /// them.
    /// </summary>
    public void ShowDrive(DriveListing listing)
    {
        _watcher?.Dispose();
        _watcher = null;
        ClearIncluded();
        if (_drive is null || _drive.Folder.Id != listing.Folder.Id)
        {
            _expanded.Clear();
        }
        _folder = null;
        _stored = null;
        SetRepositoryMode(null, null, [], false);
        _drive = listing;
        _import.IsVisible = true;
        _title.Text = listing.Folder.Name;
        _kind.Icon = AppIcons.Cloud;
        ToolTip.SetTip(_title, $"{listing.Folder.Name} — Google Drive");
        _tree.ItemsSource = listing.Entries;
        if (listing.Entries.Count == 0)
        {
            ShowEmpty();
        }
        else
        {
            _tree.IsVisible = true;
            _empty.IsVisible = false;
            _driveEmpty.IsVisible = false;
            _header.IsVisible = true;
            Highlight(_highlighted);
        }
        FolderChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Whether the empty Drive folder's explanation shows; for tests.</summary>
    internal bool ShowsDriveEmpty => _driveEmpty.IsVisible;

    /// <summary>Asks for the files to import, as the Import Existing Files button does; for tests.</summary>
    internal void RequestDriveImport() => DriveImportRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>
    /// Creates what an empty Drive folder shows: why the files already in the folder do not show, and the button that
    /// imports them.
    /// </summary>
    private StackPanel CreateDriveEmpty()
    {
        var import = LocBindings.Bind(new Button { HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center }, ContentProperty, nameof(Strings.Sidebar_ImportDriveFiles));
        import.Classes.Add("accent");
        import.Click += (_, _) => DriveImportRequested?.Invoke(this, EventArgs.Empty);
        var icon = AppTheme.Bind(new IconGlyph(AppIcons.Cloud, 32) { HorizontalAlignment = HorizontalAlignment.Center }, TextElement.ForegroundProperty, AppTheme.SecondaryText);
        return new StackPanel
        {
            Spacing = AppTheme.Space2,
            Margin = new Thickness(AppTheme.Space4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = false,
            Children =
            {
                icon,
                LocBindings.Bind(new TextBlock { FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap }, TextBlock.TextProperty, nameof(Strings.Sidebar_DriveEmpty)),
                LocBindings.Bind(
                    AppTheme.Secondary(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center }),
                    TextBlock.TextProperty,
                    nameof(Strings.Sidebar_DriveEmptyText)),
                new Border { Height = AppTheme.Space1 },
                import,
            },
        };
    }
}
