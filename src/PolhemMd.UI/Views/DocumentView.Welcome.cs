using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The welcome the preview shows in place of a blank page while the view holds only a new, empty document: what the
/// app does, the buttons to open a workspace or a file, the workspaces opened lately, and the version running.
/// </summary>
internal sealed partial class DocumentView
{
    /// <summary>How many recent workspaces the welcome lists before More….</summary>
    internal const int WelcomeRecentShown = 5;

    private TextBlock _welcomeTypingHint = null!;
    private Control[] _welcomeWorkspaceButtons = [];
    private Button _welcomeNewDocument = null!;

    // Whether New Document left the start page for the editor; a blank tab that did not starts there
    // (polhem-dev/polhem-md#310).
    private bool _started;

    // Whether the tab is laid out as the start page, so a change of it lays the tab out again.
    private bool _laidOutAsStart;

    /// <summary>
    /// Whether the tab shows the start page: the welcome over the whole tab, with no editor, while it holds a blank
    /// document in a session that starts blank tabs there (polhem-dev/polhem-md#310).
    /// </summary>
    internal bool ShowsStartPage => IsBlank && !_started && _window.OffersWelcome && _appSession.BlankTabStartsOnWelcome;
    private StackPanel _welcomeRecent = null!;
    private StackPanel _welcomeRecentList = null!;
    private TextBlock _welcomeVersion = null!;
    private Action? _unsubscribeRecent;

    /// <summary>Whether the preview shows the welcome rather than the document.</summary>
    internal bool ShowsWelcome => _welcome.IsVisible;

    private ScrollViewer CreateWelcome()
    {
        // The hint to start typing only makes sense while the editor shows.
        _welcomeTypingHint = LocBindings.Bind(
            AppTheme.Secondary(new TextBlock { FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap }),
            TextBlock.TextProperty,
            nameof(Strings.Welcome_StartTyping));
        var openFolder = LocBindings.Bind(new Button(), ContentProperty, nameof(Strings.Welcome_OpenFolder));
        openFolder.Classes.Add("accent");
        openFolder.Click += (_, _) => _ = _window.OpenFolderAsync();
        var openRepository = OnlineSourceButton.Create(AppIcons.GitHub, nameof(Strings.Welcome_OpenGitHub), nameof(Strings.MenuItem_OpenGitHubRepository));
        openRepository.Click += (_, _) => _ = _window.OpenGitHubRepositoryAsync();
        var openDriveFolder = OnlineSourceButton.Create(AppIcons.Cloud, nameof(Strings.Welcome_OpenDrive), nameof(Strings.MenuItem_OpenDriveFolder));
        openDriveFolder.Click += (_, _) => _ = _window.OpenDriveFolderAsync();
        var openFile = LocBindings.Bind(new Button(), ContentProperty, nameof(Strings.Welcome_OpenFile));
        openFile.Click += (_, _) => _ = _window.OpenAsync();
        _welcomeNewDocument = LocBindings.Bind(new Button { IsVisible = false }, ContentProperty, nameof(Strings.Welcome_NewDocument));
        _welcomeNewDocument.Classes.Add("accent");
        _welcomeNewDocument.Click += (_, _) => StartDocument();
        _welcomeRecentList = new StackPanel { Spacing = 2 };
        _welcomeRecent = new StackPanel
        {
            Spacing = AppTheme.Space1,
            Margin = new Thickness(0, AppTheme.Space3, 0, 0),
            Children =
            {
                LocBindings.Bind(AppTheme.Secondary(new TextBlock { FontSize = 12, FontWeight = FontWeight.SemiBold }), TextBlock.TextProperty, nameof(Strings.Welcome_Recent)),
                _welcomeRecentList,
            },
        };
        FillWelcomeRecent();
        EventHandler changed = (_, _) => FillWelcomeRecent();
        _window.AppSession.RecentDocumentsChanged += changed;
        _unsubscribeRecent = () => _window.AppSession.RecentDocumentsChanged -= changed;

        _welcomeVersion = LocBindings.Bind(
            AppTheme.Secondary(new TextBlock { FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center }),
            TextBlock.TextProperty,
            () => Loc.F(nameof(Strings.About_Version), Updates.AppVersion.Text));

        var onlineCaption = OnlineSourceButton.Caption(HorizontalAlignment.Center);
        var onlineButtons = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            ItemSpacing = AppTheme.Space2,
            LineSpacing = AppTheme.Space2,
            HorizontalAlignment = HorizontalAlignment.Center,
            Children = { openRepository, openDriveFolder },
        };
        _welcomeWorkspaceButtons = [openFolder, onlineCaption, onlineButtons];

        var editWithAi = Shortcuts.Display(Shortcuts.Command(Key.J));
        var features = new StackPanel
        {
            Spacing = AppTheme.Space4,
            Margin = new Thickness(0, AppTheme.Space4, 0, AppTheme.Space2),
            Children =
            {
                Feature(AppIcons.Eye, nameof(Strings.Welcome_ReadTitle), () => Loc.T(nameof(Strings.Welcome_ReadText))),
                Feature(AppIcons.PencilLine, nameof(Strings.Welcome_WriteTitle), () => Loc.T(nameof(Strings.Welcome_WriteText))),
                Feature(AppIcons.Sparkles, nameof(Strings.Welcome_AiTitle), () => Loc.F(nameof(Strings.Welcome_AiText), editWithAi)),
                Feature(AppIcons.FolderOpen, nameof(Strings.Welcome_FolderTitle), () => Loc.T(nameof(Strings.Welcome_FolderText))),
            },
        };

        var content = new StackPanel
        {
            MaxWidth = 520,
            Margin = new Thickness(AppTheme.Space4 * 2, AppTheme.Space4 * 3),
            Spacing = AppTheme.Space2,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new Image { Source = AppTheme.AppIcon, Width = 72, Height = 72, HorizontalAlignment = HorizontalAlignment.Center },
                LocBindings.Bind(
                    new TextBlock { FontSize = 22, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center },
                    TextBlock.TextProperty,
                    nameof(Strings.Welcome_Title)),
                LocBindings.Bind(
                    AppTheme.Secondary(new TextBlock { HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap }),
                    TextBlock.TextProperty,
                    nameof(Strings.Welcome_Subtitle)),
                features,
                new WrapPanel
                {
                    Orientation = Orientation.Horizontal,
                    ItemSpacing = AppTheme.Space2,
                    LineSpacing = AppTheme.Space2,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Children = { _welcomeNewDocument, openFolder, openFile },
                },
                onlineCaption,
                onlineButtons,
                _welcomeTypingHint,
                _welcomeRecent,
                new Border { Height = AppTheme.Space4 },
                LocBindings.Bind(
                    AppTheme.Secondary(new TextBlock { FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap }),
                    TextBlock.TextProperty,
                    nameof(Strings.Welcome_Star)),
                RepositoryLink.Create(),
                PrivacyPolicyLink.Create(HorizontalAlignment.Center),
                _welcomeVersion,
            },
        };
        return new ScrollViewer { Content = content, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
    }

    /// <summary>
    /// Lists the latest recent workspaces, each opening in this window when clicked, and More… for the rest; the list
    /// hides while there are none.
    /// </summary>
    private void FillWelcomeRecent()
    {
        var workspaces = _window.AppSession.Settings.RecentWorkspaces.ToList();
        var labels = RecentWorkspaceList.Labels(workspaces);
        _welcomeRecentList.Children.Clear();
        for (var i = 0; i < Math.Min(workspaces.Count, WelcomeRecentShown); i++)
        {
            _welcomeRecentList.Children.Add(RecentWorkspaceRow(workspaces[i], labels[i]));
        }
        if (workspaces.Count > WelcomeRecentShown)
        {
            var more = LocBindings.Bind(new Button { Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(AppTheme.Space1, 2) }, ContentProperty, nameof(Strings.Welcome_More));
            more.Foreground = AppTheme.AccentForeground;
            var flyout = new MenuFlyout();
            for (var i = WelcomeRecentShown; i < workspaces.Count; i++)
            {
                var workspace = workspaces[i];
                var (name, detail) = labels[i];
                var item = new MenuItem { Header = detail.Length == 0 ? name : $"{name} — {detail}" };
                ToolTip.SetTip(item, RecentWorkspaceList.FullName(workspace));
                item.Click += (_, _) => _ = _window.AppSession.OpenRecentWorkspaceAsync(workspace, _window);
                flyout.Items.Add(item);
            }
            more.Flyout = flyout;
            _welcomeRecentList.Children.Add(more);
        }
        _welcomeRecent.IsVisible = workspaces.Count > 0;
    }

    /// <summary>The icon of a recent workspace's kind: a folder, a Drive folder or a repository.</summary>
    private static Avalonia.Media.Geometry WorkspaceIcon(SavedWorkspace workspace) => workspace switch
    {
        { DriveFolderId: not null } => AppIcons.Cloud,
        { Folder: not null } or { StoredFolderBookmark: not null } => AppIcons.Folder,
        _ => AppIcons.GitHub,
    };

    /// <summary>A recent workspace on the welcome: its kind's icon, its name and, greyed, what tells it apart.</summary>
    private Button RecentWorkspaceRow(SavedWorkspace workspace, (string Name, string Detail) label)
    {
        var glyph = AppTheme.Bind(new IconGlyph(WorkspaceIcon(workspace), 14) { VerticalAlignment = VerticalAlignment.Center }, TextElement.ForegroundProperty, AppTheme.SecondaryText);
        var name = new TextBlock { Text = label.Name, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        var detail = AppTheme.Secondary(new TextBlock { Text = label.Detail, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        var row = new Button
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(AppTheme.Space1, 2),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = AppTheme.Space2, Children = { glyph, name, detail } },
        };
        ToolTip.SetTip(row, RecentWorkspaceList.FullName(workspace));
        row.Click += (_, _) => _ = _window.AppSession.OpenRecentWorkspaceAsync(workspace, _window);
        return row;
    }

    /// <summary>The names the welcome lists as recent workspaces; for tests.</summary>
    internal IReadOnlyList<string> WelcomeRecentNames() =>
        [.. _welcomeRecent.IsVisible
            ? _welcomeRecentList.Children.OfType<Button>().Select(b => b.Content is StackPanel panel ? (panel.Children[1] as TextBlock)?.Text ?? string.Empty : "…")
            : []];

    /// <summary>One of the app's features: an icon, a title and a line of text.</summary>
    /// <param name="icon">One of <see cref="AppIcons"/>.</param>
    /// <param name="title">A key of <see cref="Strings"/>.</param>
    /// <param name="text">The text in the interface language, read again when the language changes.</param>
    private static Grid Feature(Geometry icon, string title, Func<string> text)
    {
        var glyph = new IconGlyph(icon, 20) { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 0, 0) };
        TextElement.SetForeground(glyph, AppTheme.AccentForeground);
        var words = new StackPanel
        {
            Spacing = 2,
            Children =
            {
                LocBindings.Bind(new TextBlock { FontWeight = FontWeight.SemiBold }, TextBlock.TextProperty, title),
                LocBindings.Bind(AppTheme.Secondary(new TextBlock { TextWrapping = TextWrapping.Wrap }), TextBlock.TextProperty, text),
            },
        };
        Grid.SetColumn(words, 1);
        return new Grid { ColumnDefinitions = new ColumnDefinitions("32,*"), Children = { glyph, words } };
    }

    /// <summary>
    /// Shows the welcome while the view holds only a new, empty document, and the document otherwise. On the start page
    /// it offers New Document, and leaves the workspaces to the sidebar while the sidebar shows.
    /// </summary>
    internal void UpdateWelcome()
    {
        var start = ShowsStartPage;
        if (start != _laidOutAsStart)
        {
            _laidOutAsStart = start;
            // ApplyMode comes back here, with the layout up to date.
            ApplyMode(_window.Mode);
            return;
        }
        _welcome.IsVisible = IsBlank && _window.OffersWelcome;
        _previewContent.IsVisible = !IsBlank;
        _welcomeTypingHint.IsVisible = !start && _window.Mode == DocumentMode.Edit;
        _welcomeNewDocument.IsVisible = start;
        var workspaces = !start || !_appSession.Settings.ShowSidebar;
        foreach (var control in _welcomeWorkspaceButtons)
        {
            control.IsVisible = workspaces;
        }
    }

    /// <summary>Leaves the start page for the editor, to write a new document in the tab.</summary>
    internal void StartDocument()
    {
        _started = true;
        if (_window.Mode != DocumentMode.Edit)
        {
            _window.SetMode(DocumentMode.Edit);
        }
        UpdateWelcome();
        ShowState();
        _editor.Focus();
    }

    /// <summary>The version line at the foot of the welcome; for tests.</summary>
    internal string? WelcomeVersion => _welcomeVersion.Text;

    /// <summary>Whether the welcome offers to open a workspace itself, rather than leaving it to the sidebar; for tests.</summary>
    internal bool WelcomeOffersWorkspaces => _welcomeWorkspaceButtons[0].IsVisible;

    /// <summary>Whether the welcome asks to start typing; for tests.</summary>
    internal bool WelcomeAsksToType => _welcomeTypingHint.IsVisible;
}
