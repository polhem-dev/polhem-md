using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The single-view UI's first page: the workspaces and the files opened lately, with + in the top bar to open another
/// and the gear for Settings.
/// </summary>
internal sealed class HomePage : ContentPage
{
    private readonly MainView _main;
    private readonly AppSessionBase _appSession;
    private readonly StackPanel _workspaces = new();
    private readonly StackPanel _files = new();
    private readonly TextBlock _workspacesHeading = PageRow.Heading(nameof(Strings.Home_Workspaces));
    private readonly TextBlock _filesHeading = PageRow.Heading(nameof(Strings.Home_Files));
    private readonly Control _empty;

    public HomePage(MainView main, AppSessionBase appSession)
    {
        _main = main;
        _appSession = appSession;
        Header = MainView.PageTitle("Polhem MD");

        OpenFolderItem = Item(AppIcons.Folder, nameof(Strings.MenuItem_OpenFolder), main.OpenFolderAsync);
        OpenFileItem = Item(AppIcons.FileText, nameof(Strings.MenuItem_Open), main.OpenFileAsync);
        OpenAddressItem = Item(AppIcons.Globe, nameof(Strings.MenuItem_OpenUrl), main.OpenAddressAsync);
        OpenRepositoryItem = Item(AppIcons.GitHub, nameof(Strings.MenuItem_OpenGitHubRepository), main.ShowRepositoriesAsync);
        OpenDriveFolderItem = Item(AppIcons.Cloud, nameof(Strings.MenuItem_OpenDriveFolder), main.OpenDriveFolderAsync);
        OpenButton = new IconButton(AppIcons.Plus, nameof(Strings.Home_Open))
        {
            Flyout = new MenuFlyout
            {
                Placement = PlacementMode.BottomEdgeAlignedRight,
                Items = { OpenFolderItem, OpenFileItem, OpenAddressItem, new Separator(), OpenRepositoryItem, OpenDriveFolderItem },
            },
        };
        SettingsButton = new IconButton(AppIcons.Settings, nameof(Strings.Action_Settings));
        SettingsButton.Click += (_, _) => _ = main.ShowSettingsAsync();
        MainView.SetCommandBar(this, new StackPanel { Orientation = Orientation.Horizontal, Children = { OpenButton, SettingsButton } });

        var emptyIcon = AppTheme.Bind(new IconGlyph(AppIcons.FolderOpen, 32) { HorizontalAlignment = HorizontalAlignment.Center }, TextElement.ForegroundProperty, AppTheme.SecondaryText);
        _empty = new StackPanel
        {
            Spacing = AppTheme.Space2,
            Margin = new Thickness(AppTheme.Space4 * 2),
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                emptyIcon,
                LocBindings.Bind(new TextBlock { FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap }, TextBlock.TextProperty, nameof(Strings.Home_Empty)),
                LocBindings.Bind(
                    AppTheme.Secondary(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center }),
                    TextBlock.TextProperty,
                    nameof(Strings.Home_EmptyText)),
            },
        };
        var lists = new ScrollViewer
        {
            Content = new StackPanel { Margin = new Thickness(0, 0, 0, AppTheme.Space4), Children = { _workspacesHeading, _workspaces, _filesHeading, _files } },
        };
        Content = new Panel { Children = { lists, _empty } };
        Fill();
    }

    internal IconButton OpenButton { get; }

    internal MenuItem OpenFolderItem { get; }

    internal MenuItem OpenFileItem { get; }

    internal MenuItem OpenAddressItem { get; }

    internal MenuItem OpenRepositoryItem { get; }

    internal MenuItem OpenDriveFolderItem { get; }

    internal IconButton SettingsButton { get; }

    /// <summary>The rows of the recent workspaces, the latest first.</summary>
    internal IEnumerable<Button> WorkspaceRows => _workspaces.Children.OfType<Button>();

    /// <summary>The rows of the recent files, the latest first.</summary>
    internal IEnumerable<Button> FileRows => _files.Children.OfType<Button>();

    /// <summary>Whether the page says nothing was opened yet.</summary>
    internal bool ShowsEmpty => _empty.IsVisible;

    protected override Type StyleKeyOverride => typeof(ContentPage);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _appSession.RecentDocumentsChanged += OnRecentChanged;
        Fill();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _appSession.RecentDocumentsChanged -= OnRecentChanged;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnRecentChanged(object? sender, EventArgs e) => Fill();

    private void Fill()
    {
        var workspaces = _appSession.Settings.RecentWorkspaces.ToList();
        var workspaceLabels = RecentWorkspaceList.Labels(workspaces);
        _workspaces.Children.Clear();
        for (var i = 0; i < workspaces.Count; i++)
        {
            var workspace = workspaces[i];
            var row = PageRow.Create(WorkspaceIcon(workspace), new TextBlock { Text = workspaceLabels[i].Name }, workspaceLabels[i].Detail, opensPage: true);
            row.Click += (_, _) => _ = _main.OpenRecentWorkspaceAsync(workspace);
            _workspaces.Children.Add(row);
        }

        var documents = _appSession.Settings.RecentDocuments.ToList();
        var documentLabels = RecentDocumentList.Labels(documents);
        _files.Children.Clear();
        for (var i = 0; i < documents.Count; i++)
        {
            var (document, label) = (documents[i], documentLabels[i]);
            var row = PageRow.Create(DocumentIcon(document), new TextBlock { Text = label }, Place(document), opensPage: true);
            row.Click += (_, _) => _ = _main.OpenRecentDocumentAsync(document, label);
            _files.Children.Add(row);
        }

        _workspacesHeading.IsVisible = workspaces.Count > 0;
        _filesHeading.IsVisible = documents.Count > 0;
        _empty.IsVisible = workspaces.Count == 0 && documents.Count == 0;
    }

    private static MenuItem Item(Geometry icon, string key, Func<Task> open)
    {
        var item = LocBindings.Bind(new MenuItem { Icon = new IconGlyph(icon, 14) }, HeaderedSelectingItemsControl.HeaderProperty, key);
        item.Click += (_, _) => _ = open();
        return item;
    }

    /// <summary>The icon of a recent workspace's kind: a folder, a Drive folder or a repository.</summary>
    private static Geometry WorkspaceIcon(SavedWorkspace workspace) => workspace switch
    {
        { DriveFolderId: not null } => AppIcons.Cloud,
        { Folder: not null } or { StoredFolderBookmark: not null } => AppIcons.Folder,
        _ => AppIcons.GitHub,
    };

    /// <summary>The icon of where a recent document is: Google Drive, GitHub, the web or this computer.</summary>
    private static Geometry DocumentIcon(SavedDocument document) => document switch
    {
        { DriveFileId: not null } => AppIcons.Cloud,
        { GitHubFile: not null } => AppIcons.GitHub,
        { Address: not null } => AppIcons.Globe,
        _ => AppIcons.FileText,
    };

    /// <summary>
    /// Where a recent document is, short enough for a phone: the folder that holds a file, a GitHub file's repository,
    /// Google Drive, or a web page's site.
    /// </summary>
    private static string Place(SavedDocument document)
    {
        if (document.GitHubFile is { } file)
        {
            return file.FullName;
        }
        if (document.DriveFileId is not null)
        {
            return "Google Drive";
        }
        if (document.Path is { } path)
        {
            return Path.GetFileName(Path.GetDirectoryName(path)) ?? string.Empty;
        }
        return document.Address?.Host ?? string.Empty;
    }
}
