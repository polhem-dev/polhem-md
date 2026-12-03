using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Polhem.Markdown.Avalonia;
using PolhemMd.Documents;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// A window around a <see cref="DocumentView"/>: the activity bar and the sidebar at the left, the toolbar along the top,
/// the status bar along the bottom, and the AI chat at the right.
/// </summary>
internal sealed partial class DocumentWindow : Window, IDisposable
{
    private readonly Workspace _workspace;
    private readonly DocumentView _view;
    private readonly FolderSidebar _sidebar;
    private readonly Grid _body;
    private readonly Grid _panes;
    private readonly TextBlock _status;
    private readonly TextBlock _counts;
    private readonly TextBlock _titleText;
    private readonly Control _editedDot;
    private readonly IconToggleButton _sidebarButton;
    private readonly ActivityBar _activityBar;
    private readonly ContentControl _panelHost = new();
    private readonly GitHubPanel _gitHubPanel;
    private readonly Dictionary<ViewMode, IconToggleButton> _viewButtons = [];
    private readonly ChatPanel _chatPanel;
    private readonly IconToggleButton _chatButton;

    private ViewMode _viewMode;
    private bool _showSidebar;
    private bool _showChat;
    private bool _closeConfirmed;

    public DocumentWindow(Workspace workspace)
    {
        _workspace = workspace;
        Width = 1200;
        Height = 800;
        MinWidth = 480;
        MinHeight = 320;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        _sidebar = new FolderSidebar();
        _sidebar.FileActivated += (sender, path) => _ = OpenFromSidebarAsync(path);
        _sidebar.FileCreated += (sender, path) => _ = OpenNewFileAsync(path);
        _sidebar.OpenFolderRequested += (_, _) => _ = OpenFolderAsync();
        _gitHubPanel = new GitHubPanel(workspace.GitHubSession, () => workspace.GitHubClient, workspace.Settings);
        var tree = _gitHubPanel.Tree;
        tree.RepositoryFileActivated += (sender, path) => _ = OpenFromRepositoryAsync(path);
        tree.RepositoryRefreshRequested += (_, _) => _ = ListRepositoryAsync(tree.Repository!, tree.Branch);
        _gitHubPanel.RepositoryPicked += (sender, pick) => _ = ListRepositoryAsync(pick.Repository, pick.Branch ?? pick.Repository.DefaultBranch);
        _gitHubPanel.ConnectRequested += (_, _) => workspace.ShowSettings(this, SettingsPage.Connections);
        _gitHubPanel.ShownChanged += (_, _) => UpdateGitHubControls();

        _view = new DocumentView(workspace, this);
        _chatPanel = OnPanelBackground(new ChatPanel(workspace, _view), Avalonia.Controls.Primitives.TemplatedControl.BackgroundProperty);
        _sidebar.IncludedChanged += (_, _) => _chatPanel.ShowReferences(_view.OtherIncludedFiles());
        _chatPanel.HideRequested += (_, _) => ToggleChat();

        _panes = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,360") };
        _panes.Children.Add(_view);
        var chatSplitter = PaneSplitter();
        Grid.SetColumn(chatSplitter, 1);
        _panes.Children.Add(chatSplitter);
        Grid.SetColumn(_chatPanel, 2);
        _panes.Children.Add(_chatPanel);

        OnPanelBackground(_panelHost, Avalonia.Controls.Primitives.TemplatedControl.BackgroundProperty);
        _panelHost.Content = _sidebar;
        _activityBar = OnPanelBackground(new ActivityBar(SettingsButton()), Avalonia.Controls.Primitives.TemplatedControl.BackgroundProperty);
        _activityBar.Add(PanelFiles, AppIcons.Folder, nameof(Strings.Activity_Files));
        _activityBar.Add(PanelGitHub, AppIcons.GitHub, nameof(Strings.Activity_GitHub));
        _activityBar.Picked += (_, key) => PickPanel(key);
        Control sidebarColumn = _panelHost;
        _body = new Grid { ColumnDefinitions = new ColumnDefinitions("240,Auto,*") };
        _body.Children.Add(_sidebarHost);
        var sidebarSplitter = PaneSplitter();
        Grid.SetColumn(sidebarSplitter, 1);
        _body.Children.Add(sidebarSplitter);
        Grid.SetColumn(_panes, 2);
        _body.Children.Add(_panes);

        _sidebarButton = new IconToggleButton(AppIcons.PanelLeft, nameof(Strings.Action_ToggleSidebar), Shortcuts.Command(Avalonia.Input.Key.L, shift: true));
        _sidebarButton.Click += (_, _) => ToggleSidebar();
        SetUpSidebar(sidebarColumn);
        foreach (var (mode, name, icon, key) in new[]
        {
            (ViewMode.EditorOnly, nameof(Strings.View_EditorOnly), AppIcons.PencilLine, Avalonia.Input.Key.D1),
            (ViewMode.Split, nameof(Strings.View_Split), AppIcons.Columns2, Avalonia.Input.Key.D2),
            (ViewMode.PreviewOnly, nameof(Strings.View_PreviewOnly), AppIcons.Eye, Avalonia.Input.Key.D3),
        })
        {
            var button = new IconToggleButton(icon, name, Shortcuts.Command(key));
            button.Click += (_, _) => SetViewMode(mode);
            _viewButtons[mode] = button;
        }
        _chatButton = new IconToggleButton(AppIcons.Sparkles, nameof(Strings.Action_ToggleChat), Shortcuts.Command(Avalonia.Input.Key.J, shift: true));
        _chatButton.Click += (_, _) => ToggleChat();
        _titleText = new TextBlock { FontWeight = FontWeight.SemiBold, FontSize = 13, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        _editedDot = AppTheme.Bind(new Avalonia.Controls.Shapes.Ellipse { Width = 7, Height = 7, VerticalAlignment = VerticalAlignment.Center, IsVisible = false }, Avalonia.Controls.Shapes.Shape.FillProperty, AppTheme.SecondaryText);
        Loc.Bind(_editedDot, ToolTip.TipProperty, nameof(Strings.Document_Edited));
        _status = AppTheme.Bind(new TextBlock { FontSize = 11, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }, TextBlock.ForegroundProperty, AppTheme.ErrorText);
        _counts = AppTheme.Secondary(new TextBlock { FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(AppTheme.Space3, 0, 0, 0) });

        var root = new DockPanel();
        var menu = AppMenu.CreateWindowMenu(this, workspace);
        NativeMenu.SetMenu(this, menu);
        if (!OperatingSystem.IsMacOS())
        {
            var menuBar = new NativeMenuBar();
            DockPanel.SetDock(menuBar, Dock.Top);
            root.Children.Add(menuBar);
            AppMenu.BindShortcuts(this, menu);
        }
        CreateGitHubControls();
        var toolbar = BuildToolbar();
        DockPanel.SetDock(toolbar, Dock.Top);
        root.Children.Add(toolbar);
        var statusBar = BuildStatusBar();
        DockPanel.SetDock(statusBar, Dock.Bottom);
        root.Children.Add(statusBar);
        DockPanel.SetDock(_activityBar, Dock.Left);
        root.Children.Add(_activityBar);
        root.Children.Add(_body);
        Content = root;

        _showSidebar = workspace.Settings.ShowSidebar;
        _showChat = workspace.Settings.ShowChat;
        SetViewMode(workspace.Settings.ViewMode);
        ApplySidebar();
        ApplyChat();
        // The texts set in code, rather than bound, are set again in the new language.
        Loc.Follow(this, ShowDocumentState);

        Deactivated += (_, _) => _view.FlushAutoSave();
        AcceptDrops();
        Closing += OnClosing;
        Closed += (_, _) => Dispose();
    }

    /// <summary>The document the window shows, which the menus and the toolbar act on.</summary>
    internal DocumentView ActiveDocument => _view;

    internal ViewMode ViewMode => _viewMode;

    /// <summary>Whether the folder sidebar is pinned beside the document.</summary>
    internal bool ShowsSidebar => _showSidebar;

    /// <summary>Whether the AI chat is shown.</summary>
    internal bool ShowsChat => _showChat;

    /// <summary>Whether the editor's formatting buttons are shown.</summary>
    internal bool ShowsFormattingBar => _view.Editor.ShowToolbar;

    /// <summary>Raised when the view mode, or what the window shows beside the document, changes; the menu follows it.</summary>
    internal event EventHandler? ViewChanged;

    internal ChatPanel ChatPanel => _chatPanel;

    internal FolderSidebar Sidebar => _sidebar;

    /// <summary>Called by the document view before another document takes its place: the conversation goes with it.</summary>
    internal void OnDocumentReplacing(string? path) => _chatPanel.ShowDocument(path);

    /// <summary>Called by the document view once it shows another document.</summary>
    internal void OnDocumentShown()
    {
        HighlightInSidebar(_view.Document);
        _chatPanel.ShowReferences(_view.OtherIncludedFiles());
        ShowDocumentState();
    }

    /// <summary>Called by the document view once its document has a file, or another after Save As.</summary>
    internal void OnDocumentSaved(string path) => _chatPanel.OnDocumentSaved(path);

    /// <summary>Undoes in the text box that has the caret, or else in the document.</summary>
    public void Undo()
    {
        if (FocusedTextBox() is { } box)
        {
            box.Undo();
        }
        else
        {
            _view.Editor.Undo();
        }
    }

    /// <summary>Redoes in the text box that has the caret, or else in the document.</summary>
    public void Redo()
    {
        if (FocusedTextBox() is { } box)
        {
            box.Redo();
        }
        else
        {
            _view.Editor.Redo();
        }
    }

    /// <summary>Opens find in the preview while it has the focus or is all that shows, and else in the editor.</summary>
    public void Find()
    {
        if (_viewMode == ViewMode.PreviewOnly || FocusIsWithin(_view.Viewer))
        {
            _view.Viewer.OpenFind();
        }
        else
        {
            _view.Editor.OpenFind();
        }
    }

    /// <summary>Opens find and replace in the editor, showing it when only the preview shows.</summary>
    public void Replace()
    {
        _view.ShowEditor();
        _view.Editor.OpenReplace();
    }

    /// <summary>
    /// The text box that has the caret, such as the chat's prompt or a find box. The editor's text is not a text box, so
    /// with the caret there this is <see langword="null"/>.
    /// </summary>
    private TextBox? FocusedTextBox() => FocusManager?.GetFocusedElement() as TextBox;

    private bool FocusIsWithin(Visual? container) =>
        container is not null && FocusManager?.GetFocusedElement() is Visual focused
        && (focused == container || focused.GetVisualAncestors().Contains(container));

    public void ToggleChat()
    {
        _showChat = !_showChat;
        ApplyChat();
        _workspace.Settings.ShowChat = _showChat;
        _workspace.SaveSettings();
        if (_showChat)
        {
            _chatPanel.FocusPrompt();
        }
    }

    private void ApplyChat()
    {
        _panes.ColumnDefinitions[2].Width = _showChat ? new GridLength(Math.Max(_chatPanel.Bounds.Width, 360)) : new GridLength(0);
        _chatPanel.IsVisible = _showChat;
        _panes.Children[1].IsVisible = _showChat;
        _chatButton.IsChecked = _showChat;
        ViewChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ShowFolder(string folder) => _sidebar.ShowFolder(folder);

    public void SetViewMode(ViewMode mode) => SetViewMode(mode, remember: true);

    /// <summary>Shows the view mode, and keeps it for new windows only when <paramref name="remember"/> is set.</summary>
    internal void SetViewMode(ViewMode mode, bool remember)
    {
        _viewMode = mode;
        _view.ApplyViewMode(mode);
        foreach (var (buttonMode, button) in _viewButtons)
        {
            button.IsChecked = buttonMode == mode;
        }
        ViewChanged?.Invoke(this, EventArgs.Empty);
        if (remember && _workspace.Settings.ViewMode != mode)
        {
            _workspace.Settings.ViewMode = mode;
            _workspace.SaveSettings();
        }
    }

    /// <summary>Shows or hides the editor's formatting buttons, and remembers the choice for new windows.</summary>
    public void ToggleFormattingBar()
    {
        var editor = _view.Editor;
        editor.ShowToolbar = !editor.ShowToolbar;
        _workspace.Settings.ShowFormattingBar = editor.ShowToolbar;
        _workspace.SaveSettings();
        ViewChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Called when the settings change, from this window or another.</summary>
    public void OnSettingsChanged()
    {
        _view.OnSettingsChanged();
        _ = _chatPanel.UpdateModelAsync();
        ShowDocumentState();
    }

    /// <summary>Shows the document's name, its unsaved changes and its status in the toolbar and the status bar.</summary>
    internal void ShowDocumentState()
    {
        UpdateTitle();
        UpdateStatus();
    }

    private void UpdateTitle()
    {
        var document = _view.Document;
        var name = document.DisplayName;
        // Changes that auto save writes in a moment are not shown as unsaved.
        var edited = _view.ShowsUnsavedChanges;
        var title = edited ? Loc.F(nameof(Strings.Document_EditedTitle), name) : name;
        Title = OperatingSystem.IsMacOS() ? title : $"{title} - Polhem MD";
        _titleText.Text = name;
        ToolTip.SetTip(_titleText, document.Path ?? document.Address?.ToString());
        _editedDot.IsVisible = edited;
        UpdateGitHubControls();
    }

    /// <summary>The status bar's left side says only what needs the user's attention; the counts are always there.</summary>
    private void UpdateStatus()
    {
        var document = _view.Document;
        _status.Text = _view.Error
            ?? (document.IsMissingOnDisk ? Loc.T(nameof(Strings.Status_Missing)) : null);
        var text = document.Text;
        _counts.Text = Loc.F(nameof(Strings.Status_Counts), TextStatistics.CountWords(text), text.Length);
    }

    public void Dispose()
    {
        _view.Dispose();
        _sidebar.Dispose();
        _gitHubPanel.Dispose();
    }

    private static T Divider<T>(T control, AvaloniaProperty property)
        where T : Control => AppTheme.Bind(control, property, AppTheme.Divider);
}
