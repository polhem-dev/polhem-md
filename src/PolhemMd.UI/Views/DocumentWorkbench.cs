using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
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
/// The desktop layout of documents, each a <see cref="DocumentView"/> in a tab: the activity bar and the sidebar at the
/// left, the toolbar along the top, the tabs above the documents, the status bar along the bottom, and the AI chat at
/// the right. A desktop window holds one, and so does a wide browser page; what only the holder has, such as the
/// dialogs' windows, comes from its <see cref="IWorkbenchHost"/>.
/// </summary>
internal sealed partial class DocumentWorkbench : UserControl, IDocumentFrame, IDisposable
{
    private readonly AppSessionBase _appSession;
    private readonly IWorkbenchHost _host;
    private readonly List<DocumentView> _tabs = [];
    private readonly Panel _documents = new();
    private readonly DocumentTabBar _tabBar = new();
    private DocumentView _active;
    private readonly FolderSidebar _sidebar;
    private readonly Grid _body;
    private readonly Grid _panes;
    private readonly TextBlock _status;
    private readonly TextBlock _counts;
    private readonly StackPanel _downloadNote;
    private readonly TextBlock _titleText;
    private readonly Control _editedDot;
    private readonly IconToggleButton _sidebarButton;
    private readonly IconButton _backButton;
    private readonly IconButton _forwardButton;
    private readonly ActivityBar _activityBar;
    private readonly ContentControl _panelHost = new();
    private readonly Dictionary<DocumentMode, IconToggleButton> _modeButtons = [];
    private readonly ChatPanel _chatPanel;
    private readonly IconToggleButton _chatButton;

    private DocumentMode _mode;
    private bool _showSidebar;
    private bool _showChat;

    /// <summary>A note about something the workbench did, such as the tabs a branch switch closed, until another document shows.</summary>
    private string? _note;

    /// <summary>The app's session the workbench belongs to.</summary>
    public AppSessionBase AppSession => _appSession;

    /// <summary>What holds the workbench.</summary>
    internal IWorkbenchHost Host => _host;

    bool IDocumentFrame.CanPinOutline => true;

    bool IDocumentFrame.OffersWelcome => true;

    bool IDocumentFrame.CanSplitPreview => true;

    bool IDocumentFrame.ShowsSplitButton => false;

    /// <param name="appSession">The app's session.</param>
    /// <param name="host">What holds the workbench.</param>
    /// <param name="footer">What the host shows at the right of the status bar, if anything.</param>
    /// <param name="toolbarIsTitleBar">
    /// Whether the toolbar is the window's title bar, as on macOS: it then names the document and leaves room for the
    /// window buttons at its left.
    /// </param>
    public DocumentWorkbench(AppSessionBase appSession, IWorkbenchHost host, Control? footer = null, bool toolbarIsTitleBar = false)
    {
        _appSession = appSession;
        _host = host;

        _sidebar = new FolderSidebar();
        _sidebar.FileActivated += (sender, path) => _ = OpenFileHereAsync(path, preview: true);
        _sidebar.FileActivatedInNewTab += (sender, path) => _ = OpenFileHereAsync(path, preview: false);
        _sidebar.FileCreated += (sender, path) => _ = OpenNewFileAsync(path);
        _sidebar.OpenFolderRequested += (_, _) => _ = OpenFolderAsync();
        _sidebar.OpenRepositoryRequested += (_, _) => _ = OpenGitHubRepositoryAsync();
        _sidebar.OpenDriveFolderRequested += (_, _) => _ = OpenDriveFolderAsync();
        _sidebar.OpenAddressRequested += (_, _) => _ = OpenAddressAsync();
        _sidebar.OffersWebAddress = appSession.BlankTabStartsOnWelcome;
        _sidebar.CloseWorkspaceRequested += (_, _) => _ = CloseWorkspaceAsync();
        _sidebar.RepositoryFileActivated += (sender, path) => _ = OpenFromRepositoryAsync(path, preview: true);
        _sidebar.RepositoryFileActivatedInNewTab += (sender, path) => _ = OpenFromRepositoryAsync(path, preview: false);
        _sidebar.RepositoryRefreshRequested += (_, _) => _ = ListRepositoryAsync(_sidebar.Repository!, _sidebar.Branch);
        _sidebar.DriveFileActivated += (sender, id) => _ = OpenFromDriveAsync(id, preview: true);
        _sidebar.DriveFileActivatedInNewTab += (sender, id) => _ = OpenFromDriveAsync(id, preview: false);
        _sidebar.StoredFileActivated += (sender, key) => _ = OpenFromStoredAsync(key, preview: true);
        _sidebar.StoredFileActivatedInNewTab += (sender, key) => _ = OpenFromStoredAsync(key, preview: false);
        _sidebar.StoredRefreshRequested += (_, _) => _ = RefreshStoredFolderAsync();
        _sidebar.DriveRefreshRequested += (_, _) => _ = RefreshDriveFolderAsync(quiet: false);
        _sidebar.DriveImportRequested += (_, _) => _ = ImportDriveFilesAsync();
        _sidebar.CreateDriveFile = CreateDriveFileAsync;
        _sidebar.FolderChanged += (_, _) => OnWorkspaceShown();
        _sidebar.BranchPicked += (sender, branch) => _ = SwitchBranchAsync(branch);
        _searchPanel = CreateSearchPanel();

        _active = new DocumentView(appSession, this);
        _tabs.Add(_active);
        _documents.Children.Add(_active);
        _tabBar.TabPicked += (_, view) => ShowTab(view);
        _tabBar.TabKept += (_, view) => view.IsPreview = false;
        _tabBar.TabCloseRequested += (sender, view) => _ = CloseTabAsync(view);
        var documentArea = new DockPanel();
        DockPanel.SetDock(_tabBar, Dock.Top);
        documentArea.Children.Add(_tabBar);
        documentArea.Children.Add(_documents);
        _chatPanel = OnPanelBackground(new ChatPanel(appSession, _active), Avalonia.Controls.Primitives.TemplatedControl.BackgroundProperty);
        _sidebar.IncludedChanged += (_, _) => _chatPanel.ShowReferences(_active.OtherIncludedFiles());
        _chatPanel.HideRequested += (_, _) => ToggleChat();

        _panes = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,360") };
        _panes.Children.Add(documentArea);
        var chatSplitter = AppTheme.PaneSplitter();
        Grid.SetColumn(chatSplitter, 1);
        _panes.Children.Add(chatSplitter);
        Grid.SetColumn(_chatPanel, 2);
        _panes.Children.Add(_chatPanel);

        OnPanelBackground(_panelHost, Avalonia.Controls.Primitives.TemplatedControl.BackgroundProperty);
        _panelHost.Content = _sidebar;
        _activityBar = OnPanelBackground(new ActivityBar(SettingsButton()), Avalonia.Controls.Primitives.TemplatedControl.BackgroundProperty);
        _activityBar.Add(PanelFiles, AppIcons.Folder, nameof(Strings.Activity_Explorer));
        _activityBar.Add(PanelSearch, AppIcons.Search, nameof(Strings.Activity_Search), FindInFolderGesture);
        _activityBar.Picked += (_, key) => PickPanel(key);
        Control sidebarColumn = _panelHost;
        _body = new Grid { ColumnDefinitions = new ColumnDefinitions("240,Auto,*") };
        _body.Children.Add(_sidebarHost);
        var sidebarSplitter = AppTheme.PaneSplitter();
        Grid.SetColumn(sidebarSplitter, 1);
        _body.Children.Add(sidebarSplitter);
        Grid.SetColumn(_panes, 2);
        _body.Children.Add(_panes);

        _sidebarButton = new IconToggleButton(AppIcons.PanelLeft, nameof(Strings.Action_ToggleSidebar), Shortcuts.Command(Avalonia.Input.Key.L, shift: true));
        _sidebarButton.Click += (_, _) => ToggleSidebar();
        _backButton = new IconButton(AppIcons.ArrowLeft, nameof(Strings.MenuItem_Back), Shortcuts.Command(Avalonia.Input.Key.OemOpenBrackets)) { IsEnabled = false };
        _backButton.Click += (_, _) => GoBack();
        _forwardButton = new IconButton(AppIcons.ArrowRight, nameof(Strings.MenuItem_Forward), Shortcuts.Command(Avalonia.Input.Key.OemCloseBrackets)) { IsEnabled = false };
        _forwardButton.Click += (_, _) => GoForward();
        SetUpSidebar(sidebarColumn);
        foreach (var (mode, name, icon) in new[]
        {
            (DocumentMode.Read, nameof(Strings.Mode_Read), AppIcons.BookOpen),
            (DocumentMode.Edit, nameof(Strings.Mode_Edit), AppIcons.PencilLine),
        })
        {
            var button = new IconToggleButton(icon, name, ModeGesture);
            button.Click += (_, _) => SetMode(mode);
            _modeButtons[mode] = button;
        }
        _chatButton = new IconToggleButton(AppIcons.Sparkles, nameof(Strings.Action_ToggleChat), Shortcuts.ToggleChat);
        _chatButton.Click += (_, _) => ToggleChat();
        _titleText = new TextBlock { FontWeight = FontWeight.SemiBold, FontSize = 13, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        _editedDot = AppTheme.Bind(new Avalonia.Controls.Shapes.Ellipse { Width = 7, Height = 7, VerticalAlignment = VerticalAlignment.Center, IsVisible = false }, Avalonia.Controls.Shapes.Shape.FillProperty, AppTheme.SecondaryText);
        LocBindings.Bind(_editedDot, ToolTip.TipProperty, nameof(Strings.Document_Edited));
        _status = AppTheme.Bind(new TextBlock { FontSize = 11, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }, TextBlock.ForegroundProperty, AppTheme.ErrorText);
        _counts = AppTheme.Secondary(new TextBlock { FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(AppTheme.Space3, 0, 0, 0) });
        _downloadNote = AppTheme.Bind(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = AppTheme.Space1,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, AppTheme.Space3, 0),
            IsVisible = false,
            Children =
            {
                new IconGlyph(AppIcons.Download, 12) { VerticalAlignment = VerticalAlignment.Center },
                LocBindings.Bind(new TextBlock { FontSize = 11, VerticalAlignment = VerticalAlignment.Center }, TextBlock.TextProperty, nameof(Strings.Status_SavesByDownload)),
            },
        }, Avalonia.Controls.Documents.TextElement.ForegroundProperty, AppTheme.SecondaryText);

        var root = new DockPanel();
        CreateGitHubControls();
        CreateFolderPlace();
        CreateWebAddressControl();
        Toolbar = BuildToolbar(toolbarIsTitleBar);
        DockPanel.SetDock(Toolbar, Dock.Top);
        root.Children.Add(Toolbar);
        var statusBar = BuildStatusBar(footer);
        DockPanel.SetDock(statusBar, Dock.Bottom);
        root.Children.Add(statusBar);
        DockPanel.SetDock(_activityBar, Dock.Left);
        root.Children.Add(_activityBar);
        root.Children.Add(_body);
        Content = root;

        _showSidebar = appSession.Settings.ShowSidebar;
        _showChat = appSession.Settings.ShowChat;
        SetMode(appSession.Settings.Mode);
        BindTabKeys();
        ApplySidebar();
        ApplyChat();
        // The texts set in code, rather than bound, are set again in the new language.
        Loc.Follow(this, () => ShowDocumentState(_active));
        AcceptDrops();
    }

    /// <summary>Called when the host loses the focus: the document shown saves what auto save would save.</summary>
    public void OnHostDeactivated() => _active.FlushAutoSave();

    /// <summary>Called when the host gets the focus back: a Drive file or folder shown may have changed elsewhere meanwhile.</summary>
    public void OnHostActivated()
    {
        _ = _active.CheckDriveFileAsync();
        _ = RefreshDriveFolderAsync(quiet: true);
    }

    /// <inheritdoc/>
    public ILauncher Launcher => TopLevel.GetTopLevel(this)?.Launcher ?? throw new InvalidOperationException("The workbench is not shown.");

    /// <inheritdoc/>
    public IStorageProvider StorageProvider => TopLevel.GetTopLevel(this)?.StorageProvider ?? throw new InvalidOperationException("The workbench is not shown.");

    /// <inheritdoc/>
    public Task<TResult> ShowAsync<TResult>(DialogForm<TResult> form) => _host.ShowAsync(form);

    /// <inheritdoc/>
    public void Activate() => _host.Activate();

    private IFocusManager? FocusManager => TopLevel.GetTopLevel(this)?.FocusManager;

    private IClipboard? Clipboard => TopLevel.GetTopLevel(this)?.Clipboard;

    /// <summary>The title <see cref="IWorkbenchHost.OnTitleChanged"/> was last given.</summary>
    public string Title { get; private set; } = string.Empty;

    /// <summary>The document of the tab shown, which the menus and the toolbar act on.</summary>
    public DocumentView ActiveDocument => _active;

    /// <summary>Whether the status bar says saving the document shown downloads a new file.</summary>
    internal bool ShowsDownloadNote => _downloadNote.IsVisible;

    /// <summary>Whether the workbench is for reading its document or editing its documents.</summary>
    public DocumentMode Mode => _mode;

    /// <summary>Whether the toolbar and the status bar show the tools that act on the document; for tests.</summary>
    internal bool ShowsDocumentTools => _counts.IsVisible && _modeButtons.Values.All(b => b.IsVisible);

    /// <summary>The keys that switch between Read and Edit.</summary>
    internal static KeyGesture ModeGesture => Shortcuts.ToggleMode;


    /// <summary>Whether the folder sidebar is pinned beside the document.</summary>
    internal bool ShowsSidebar => _showSidebar;

    /// <summary>Whether the AI chat is shown.</summary>
    internal bool ShowsChat => _showChat;

    /// <summary>Whether the editor's formatting buttons are shown.</summary>
    internal bool ShowsFormattingBar => _active.Editor.ShowToolbar;

    /// <summary>Raised when the view mode, or what the workbench shows beside the document, changes; the menu follows it.</summary>
    internal event EventHandler? ViewChanged;

    internal ChatPanel ChatPanel => _chatPanel;

    public FolderSidebar Sidebar => _sidebar;

    /// <summary>Called by a tab before another document takes its place: the conversation goes with it.</summary>
    public void OnDocumentReplacing(DocumentView view, string? path) => _chatPanel.ShowDocument(view, path);

    /// <summary>Called by a tab once it shows another document.</summary>
    public void OnDocumentShown(DocumentView view)
    {
        _note = null;
        if (view == _active)
        {
            HighlightInSidebar(view.Document);
            _chatPanel.ShowReferences(view.OtherIncludedFiles());
            _chatPanel.ShowHints();
        }
        ShowDocumentState(view);
        RememberRecent(view);
    }

    /// <summary>Called by a tab once its document has a file, or another after Save As.</summary>
    public void OnDocumentSaved(DocumentView view, string path)
    {
        _chatPanel.OnDocumentSaved(view, path);
        RememberRecent(view);
    }

    /// <summary>Puts the tab's document at the top of File > Open Recent, unless it is a tab of the last run opening again.</summary>
    private void RememberRecent(DocumentView view)
    {
        if (!_restoring)
        {
            _appSession.RememberRecent(view.Document, view.Document.GitHub?.File is { } file && IsOnDefaultBranch(file));
        }
    }

    /// <summary>Undoes in the text box that has the caret, or else in the document.</summary>
    public void Undo()
    {
        if (FocusedTextBox() is { } box)
        {
            box.Undo();
        }
        else
        {
            _active.Editor.Undo();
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
            _active.Editor.Redo();
        }
    }

    /// <summary>Opens find in the preview while it has the focus or is all that shows, and else in the editor.</summary>
    public void Find()
    {
        if (_mode == DocumentMode.Read || !_active.SplitPreview || FocusIsWithin(_active.Viewer))
        {
            _active.Viewer.OpenFind();
        }
        else
        {
            _active.Editor.OpenFind();
        }
    }

    /// <summary>Opens find and replace in the editor, showing it when only the preview shows.</summary>
    public void Replace()
    {
        _active.ShowEditor();
        _active.Editor.OpenReplace();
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
        _appSession.Settings.ShowChat = _showChat;
        _appSession.SaveSettings();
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

    public void SetMode(DocumentMode mode) => SetMode(mode, remember: true);

    /// <summary>Switches between Read and Edit, and keeps the mode for new windows only when <paramref name="remember"/> is set.</summary>
    public void SetMode(DocumentMode mode, bool remember)
    {
        _mode = mode;
        _tabBar.IsVisible = mode == DocumentMode.Edit;
        _active.ApplyMode(mode);
        _chatPanel.ShowHints();
        foreach (var (buttonMode, button) in _modeButtons)
        {
            button.IsChecked = buttonMode == mode;
        }
        ViewChanged?.Invoke(this, EventArgs.Empty);
        if (remember && _appSession.Settings.Mode != mode)
        {
            _appSession.Settings.Mode = mode;
            _appSession.SaveSettings();
        }
    }

    /// <summary>Switches from Read to Edit, or back.</summary>
    public void ToggleMode() => SetMode(_mode == DocumentMode.Read ? DocumentMode.Edit : DocumentMode.Read);

    /// <summary>Shows or hides the preview beside the editor in the tab shown, switching to Edit first in Read.</summary>
    public void ToggleSplitPreview()
    {
        if (_mode == DocumentMode.Read)
        {
            SetMode(DocumentMode.Edit);
            if (_active.SplitPreview)
            {
                return;
            }
        }
        _active.ToggleSplitPreview();
    }

    /// <summary>Called by the tab shown once it shows or hides its preview; the menu follows it.</summary>
    public void OnSplitPreviewChanged() => ViewChanged?.Invoke(this, EventArgs.Empty);

    /// <summary>Shows or hides the editor's formatting buttons, and remembers the choice for new windows.</summary>
    public void ToggleFormattingBar()
    {
        var show = !_active.Editor.ShowToolbar;
        foreach (var tab in _tabs)
        {
            tab.Editor.ShowToolbar = show;
        }
        _appSession.Settings.ShowFormattingBar = show;
        _appSession.SaveSettings();
        ViewChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Called when the settings change, from this workbench or another.</summary>
    public void OnSettingsChanged()
    {
        foreach (var tab in _tabs)
        {
            tab.OnSettingsChanged();
        }
        _ = _chatPanel.UpdateModelAsync();
        ShowDocumentState();
    }

    /// <summary>
    /// Shows the name and unsaved changes of <paramref name="view"/> in its tab and, when it is the tab shown, in the
    /// toolbar, with its status in the status bar.
    /// </summary>
    public void ShowDocumentState(DocumentView view)
    {
        _tabBar.Show(_tabs, _active, Workspace);
        _searchPanel.OnTabsChanged();
        if (view == _active)
        {
            ShowDocumentState();
        }
        _appSession.OnDocumentsChanged();
    }

    private void ShowDocumentState()
    {
        UpdateTitle();
        UpdateStatus();
        _backButton.IsEnabled = _active.CanGoBack;
        _forwardButton.IsEnabled = _active.CanGoForward;
    }

    /// <summary>Goes back to the document the tab shown showed before.</summary>
    public void GoBack() => _ = _active.GoAsync(forward: false);

    /// <summary>Goes forward again to the document the tab shown went back from.</summary>
    public void GoForward() => _ = _active.GoAsync(forward: true);

    private void UpdateTitle()
    {
        var document = _active.Document;
        var name = document.Name;
        // Changes that auto save writes in a moment are not shown as unsaved.
        var edited = _active.ShowsUnsavedChanges;
        var title = edited ? Loc.F(nameof(Strings.Document_EditedTitle), name) : name;
        if (Workspace is { } workspace)
        {
            title = $"{title} — {workspace.Title}";
        }
        Title = title;
        _host.OnTitleChanged(title);
        _titleText.Text = name;
        ToolTip.SetTip(_titleText, document.Path ?? document.Address?.ToString());
        _editedDot.IsVisible = edited;
        UpdateGitHubControls();
        UpdateFolderPlace();
        UpdateWebAddress();
    }

    /// <summary>The status bar's left side says only what needs the user's attention; the counts are always there.</summary>
    private void UpdateStatus()
    {
        var document = _active.Document;
        _status.Text = _active.Error
            ?? (document.IsMissingOnDisk ? Loc.T(nameof(Strings.Status_Missing)) : null)
            ?? _note;
        _downloadNote.IsVisible = _active.SavesByDownload;
        // The start page has no document for the mode, export and counts to act on (polhem-dev/polhem-md#310).
        var start = _active.ShowsStartPage;
        foreach (var button in _modeButtons.Values)
        {
            button.IsVisible = !start;
        }
        if (ExportButton is not null)
        {
            ExportButton.IsVisible = !start;
        }
        _counts.IsVisible = !start;
        var text = document.Text;
        _counts.Text = Loc.F(nameof(Strings.Status_Counts), TextStatistics.CountWords(text), text.Length);
    }

    public void Dispose()
    {
        foreach (var tab in _tabs)
        {
            tab.Dispose();
        }
        _sidebar.Dispose();
        _searchPanel.Dispose();
    }

    private static T Divider<T>(T control, AvaloniaProperty property)
        where T : Control => AppTheme.Bind(control, property, AppTheme.Divider);
}
