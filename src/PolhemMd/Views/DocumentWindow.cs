using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using Polhem.Markdown;
using Polhem.Markdown.Avalonia;
using PolhemMd.AI;
using PolhemMd.Documents;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// A window with one Markdown document: the folder sidebar, the editor and the preview side by side, and a status bar.
/// </summary>
internal sealed partial class DocumentWindow : Window, IDocumentHost, IDisposable
{
    private static readonly TimeSpan s_autoSaveDelay = TimeSpan.FromSeconds(1);

    private static readonly FilePickerFileType s_markdownFiles = new("Markdown")
    {
        Patterns = [.. DocumentFile.MarkdownExtensions.Select(e => "*" + e)],
        AppleUniformTypeIdentifiers = ["net.daringfireball.markdown", "public.plain-text"],
        MimeTypes = ["text/markdown"],
    };

    private readonly Workspace _workspace;
    private readonly MarkdownEditor _editor;
    private readonly MarkdownViewer _viewer;
    private readonly ScrollViewer _viewerScroll;
    private readonly Border _viewerColumn;
    private readonly MarkdownReader _reader;
    private readonly Panel _preview;
    private readonly Panel _previewContent;
    private readonly Control _welcome;
    private readonly FolderSidebar _sidebar;
    private readonly Grid _body;
    private readonly Grid _panes;
    private readonly Control _editorArea;
    private readonly TextBlock _status;
    private readonly TextBlock _counts;
    private readonly TextBlock _titleText;
    private readonly Control _editedDot;
    private readonly IconToggleButton _sidebarButton;
    private readonly ActivityBar _activityBar;
    private readonly ContentControl _panelHost = new();
    private readonly GitHubPanel _gitHubPanel;
    private readonly Dictionary<ViewMode, IconToggleButton> _viewButtons = [];
    private readonly Debouncer _autoSave;
    private readonly EditReview _review;
    private readonly InlineAssist _inline;
    private readonly AiTextMarks _aiText;
    private readonly ChatPanel _chatPanel;
    private readonly IconToggleButton _chatButton;

    private MarkdownDocument _document = MarkdownDocument.CreateUntitled();
    private FileChangeWatcher? _fileWatcher;
    private ViewMode _viewMode;
    private bool _showSidebar;
    private bool _showChat;
    private bool _loadingText;
    private bool _closeConfirmed;
    private bool _askingAboutDiskChange;
    private string? _error;

    public DocumentWindow(Workspace workspace)
    {
        _workspace = workspace;
        Width = 1200;
        Height = 800;
        MinWidth = 480;
        MinHeight = 320;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        // NOTE: the debouncer and the file watchers report on timer threads, so they post to the dispatcher this window
        // was made on. Looking up `Dispatcher.UIThread` there instead would, while no UI thread is set, as between two
        // headless tests, make the timer thread the UI thread.
        _autoSave = new Debouncer(s_autoSaveDelay, () => Dispatcher.Post(AutoSaveNow));

        // The Edit menu's Find and Replace take the find keys, so the editor leaves them to it.
        _editor = new MarkdownEditor { WordWrap = true, ShowToolbar = workspace.Settings.ShowFormattingBar, HandleFindShortcuts = false, LineSpacing = ProseLineSpacing, TextMaxWidth = PreviewMaxWidth - 64 };
        // The toolbar's undo and redo are disabled until there is a step to take, and the theme fills a disabled button
        // with gray; the other toolbar buttons have no fill, so neither do these.
        _editor.Resources["ButtonBackgroundDisabled"] = Brushes.Transparent;
        _editor.Resources["ButtonBorderBrushDisabled"] = Brushes.Transparent;
        _viewer = new MarkdownViewer { CjkFontFamily = AppFonts.Cjk(CultureInfo.CurrentUICulture), CodeFontFamily = AppFonts.Code, ZoomImages = true };
        _viewer.LinkActivated += OnLinkActivated;
        // The preview's text stays in a column of a comfortable reading width, centred in a wide pane.
        _viewerColumn = new Border { Padding = new Thickness(32, 20, 32, 40), MaxWidth = PreviewMaxWidth, HorizontalAlignment = HorizontalAlignment.Center, Child = _viewer };
        _viewerScroll = new ScrollViewer { Content = _viewerColumn, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        _reader = CreateReader();
        _previewContent = new Panel { Children = { _viewerScroll, _reader } };
        _welcome = CreateWelcome();
        var loadingBar = CreateLoadingBar();
        DockPanel.SetDock(loadingBar, Dock.Top);
        var imagesBar = CreateImagesBar();
        DockPanel.SetDock(imagesBar, Dock.Top);
        var accessBar = CreateAccessBar();
        DockPanel.SetDock(accessBar, Dock.Top);
        _preview = new DockPanel { Children = { loadingBar, imagesBar, accessBar, new Panel { Children = { _previewContent, _welcome } } } };
        _ = new SourceSync(_editor, _viewer, _viewerScroll);
        _editor.PropertyChanged += (_, e) =>
        {
            if (e.Property == MarkdownEditor.MarkdownProperty)
            {
                OnTextEdited();
            }
        };

        _sidebar = new FolderSidebar();
        _sidebar.FileActivated += (sender, path) => _ = OpenFromSidebarAsync(path);
        _sidebar.FileCreated += (sender, path) => _ = OpenNewFileAsync(path);
        _sidebar.OpenFolderRequested += (_, _) => _ = OpenFolderAsync();
        _gitHubPanel = new GitHubPanel(workspace.GitHubSession, () => workspace.GitHubClient);
        var tree = _gitHubPanel.Tree;
        tree.RepositoryFileActivated += (sender, path) => _ = OpenFromRepositoryAsync(path);
        tree.BranchSelected += (sender, branch) => _ = ListRepositoryAsync(tree.Repository!, branch);
        tree.RepositoryRefreshRequested += (_, _) => _ = ListRepositoryAsync(tree.Repository!, tree.Branch);
        _gitHubPanel.RepositoryPicked += (sender, repository) => _ = ListRepositoryAsync(repository, repository.DefaultBranch);
        _gitHubPanel.SignOutRequested += (_, _) => _ = SignOutOfGitHubAsync();

        var overlay = new Canvas();
        _review = new EditReview(_editor, overlay);
        _inline = new InlineAssist(workspace, _editor, overlay, () => _document.DisplayName);
        _aiText = new AiTextMarks(_editor, () => _workspace.Settings.MarkAiText);
        _review.Applied += (_, ranges) =>
        {
            foreach (var (start, length) in ranges)
            {
                _aiText.Add(start, length);
            }
        };
        _inline.Applied += (_, range) => _aiText.Add(range.Start, range.Length);
        var editWithAi = Loc.Bind(new MenuItem { InputGesture = Shortcuts.Command(Avalonia.Input.Key.J) }, HeaderedSelectingItemsControl.HeaderProperty, nameof(Strings.MenuItem_EditWithAi));
        editWithAi.Click += (_, _) => EditWithAi();
        _editor.ContextMenu = new ContextMenu { Items = { editWithAi } };
        var editorArea = new DockPanel();
        DockPanel.SetDock(_review.Bar, Dock.Top);
        editorArea.Children.Add(_review.Bar);
        editorArea.Children.Add(new Panel { Children = { _editor, overlay } });
        _editorArea = editorArea;

        _chatPanel = OnPanelBackground(new ChatPanel(workspace, this), Avalonia.Controls.Primitives.TemplatedControl.BackgroundProperty);
        _sidebar.IncludedChanged += (_, _) => _chatPanel.ShowReferences(OtherIncludedFiles());
        _chatPanel.HideRequested += (_, _) => ToggleChat();

        _panes = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,*,Auto,360") };
        _panes.Children.Add(editorArea);
        var paneSplitter = PaneSplitter();
        Grid.SetColumn(paneSplitter, 1);
        _panes.Children.Add(paneSplitter);
        Grid.SetColumn(_preview, 2);
        _panes.Children.Add(_preview);
        var chatSplitter = PaneSplitter();
        Grid.SetColumn(chatSplitter, 3);
        _panes.Children.Add(chatSplitter);
        Grid.SetColumn(_chatPanel, 4);
        _panes.Children.Add(_chatPanel);

        OnPanelBackground(_panelHost, Avalonia.Controls.Primitives.TemplatedControl.BackgroundProperty);
        _panelHost.Content = _sidebar;
        // Off macOS, where the app menu has no Settings, the settings button sits at the bottom of the activity bar.
        _activityBar = OnPanelBackground(new ActivityBar(OperatingSystem.IsMacOS() ? null : SettingsButton()), Avalonia.Controls.Primitives.TemplatedControl.BackgroundProperty);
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
        var toolbar = BuildToolbar();
        DockPanel.SetDock(toolbar, Dock.Top);
        root.Children.Add(toolbar);
        var gitHubBar = CreateGitHubBar();
        DockPanel.SetDock(gitHubBar, Dock.Top);
        root.Children.Add(gitHubBar);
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
        ApplyDocumentFont();
        ApplySidebar();
        ApplyChat();
        UpdateWelcome();
        // The texts set in code, rather than bound, are set again in the new language.
        Loc.Follow(this, () =>
        {
            ApplyDocumentFont();
            _editor.ToolbarLabels = PackageTexts.ToolbarLabels();
            _editor.ToolbarMoreLabel = Loc.T(nameof(Strings.Md_More));
            _editor.FindBarLabels = PackageTexts.FindBarLabels();
            _viewer.FindBarLabels = PackageTexts.FindBarLabels();
            UpdateTitle();
            UpdateStatus();
        });

        Deactivated += (_, _) => FlushAutoSave();
        AcceptDrops();
        Closing += OnClosing;
        Closed += (_, _) => Dispose();
    }

    /// <summary>The document's file, or <see langword="null"/> while it has never been saved.</summary>
    public string? DocumentPath => _document.Path;

    /// <summary>Whether the window holds only a new document that nothing was typed into, so a file can take its place.</summary>
    public bool IsBlank => _document.Path is null && _document.Address is null && _document.Text.Length == 0;

    internal MarkdownDocument Document => _document;

    internal ViewMode ViewMode => _viewMode;

    /// <summary>Whether the folder sidebar is pinned beside the document.</summary>
    internal bool ShowsSidebar => _showSidebar;

    /// <summary>Whether the AI chat is shown.</summary>
    internal bool ShowsChat => _showChat;

    /// <summary>Whether the editor's formatting buttons are shown.</summary>
    internal bool ShowsFormattingBar => _editor.ShowToolbar;

    /// <summary>Raised when the view mode, or what the window shows beside the document, changes; the menu follows it.</summary>
    internal event EventHandler? ViewChanged;

    internal EditReview Review => _review;

    internal ChatPanel ChatPanel => _chatPanel;

    internal InlineAssist Inline => _inline;

    internal FolderSidebar Sidebar => _sidebar;

    internal AiTextMarks AiText => _aiText;

    internal MarkdownEditor Editor => _editor;

    internal MarkdownViewer Viewer => _viewer;

    string IDocumentHost.Text => _editor.Markdown ?? string.Empty;

    (int Start, int Length) IDocumentHost.Selection => (_editor.SelectionStart, _editor.SelectionLength);

    string IDocumentHost.DocumentName => _document.DisplayName;

    bool IDocumentHost.IsReadOnly => _document.IsReadOnly;

    IReadOnlyList<ReferenceDocument> IDocumentHost.ReferenceDocuments()
    {
        var documents = new List<ReferenceDocument>();
        foreach (var path in OtherIncludedFiles())
        {
            // A document open in a window is sent as the user has it there, edits not yet saved included.
            if (_workspace.FindWindow(path) is { } open)
            {
                documents.Add(ReferenceDocument.Create(path, open.Document.Text));
                continue;
            }
            try
            {
                documents.Add(ReferenceDocument.Create(path, DocumentFile.Read(path).Text));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A file that was moved or cannot be read is left out of the request.
            }
        }
        return documents;
    }

    /// <summary>The files included in the chat from the sidebar, other than this window's document.</summary>
    private List<string> OtherIncludedFiles() =>
        [.. _sidebar.IncludedFiles.Where(p => _document.Path is not { } own || !Workspace.PathsEqual(p, own))];

    void IDocumentHost.ShowProposedEdits(EditPlan plan)
    {
        if (_viewMode == ViewMode.PreviewOnly)
        {
            SetViewMode(ViewMode.Split);
        }
        _review.Show(plan);
    }

    /// <summary>Opens the AI command card on the selection, or on the paragraph at the caret.</summary>
    public void EditWithAi()
    {
        if (_viewMode == ViewMode.PreviewOnly)
        {
            SetViewMode(ViewMode.Split);
        }
        _inline.Open();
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
            _editor.Undo();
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
            _editor.Redo();
        }
    }

    /// <summary>Opens find in the preview while it has the focus or is all that shows, and else in the editor.</summary>
    public void Find()
    {
        if (_viewMode == ViewMode.PreviewOnly || FocusIsWithin(_viewer))
        {
            _viewer.OpenFind();
        }
        else
        {
            _editor.OpenFind();
        }
    }

    /// <summary>Opens find and replace in the editor, showing it when only the preview shows.</summary>
    public void Replace()
    {
        if (_viewMode == ViewMode.PreviewOnly)
        {
            SetViewMode(ViewMode.Split);
        }
        _editor.OpenReplace();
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
        _panes.ColumnDefinitions[4].Width = _showChat ? new GridLength(Math.Max(_chatPanel.Bounds.Width, 360)) : new GridLength(0);
        _chatPanel.IsVisible = _showChat;
        _panes.Children[3].IsVisible = _showChat;
        _chatButton.IsChecked = _showChat;
        ViewChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ShowFolder(string folder) => _sidebar.ShowFolder(folder);

    public void SetViewMode(ViewMode mode) => SetViewMode(mode, remember: true);

    /// <summary>Shows the view mode, and keeps it for new windows only when <paramref name="remember"/> is set.</summary>
    private void SetViewMode(ViewMode mode, bool remember)
    {
        _viewMode = mode;
        var columns = _panes.ColumnDefinitions;
        columns[0].Width = mode == ViewMode.PreviewOnly ? new GridLength(0) : GridLength.Star;
        columns[2].Width = mode == ViewMode.EditorOnly ? new GridLength(0) : GridLength.Star;
        _editorArea.IsVisible = mode != ViewMode.PreviewOnly;
        _preview.IsVisible = mode != ViewMode.EditorOnly;
        ShowPreviewIn(mode == ViewMode.PreviewOnly ? _reader : _viewerScroll);
        UpdateWelcome();
        _panes.Children[1].IsVisible = mode == ViewMode.Split;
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
        _editor.ShowToolbar = !_editor.ShowToolbar;
        _workspace.Settings.ShowFormattingBar = _editor.ShowToolbar;
        _workspace.SaveSettings();
        ViewChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Called when the settings change, from this window or another.</summary>
    /// <summary>The widest the preview's column of text grows, its margins included.</summary>
    private const double PreviewMaxWidth = 820;

    /// <summary>The editor's line height, as a multiple of the font's: the package's suggestion for prose.</summary>
    private const double ProseLineSpacing = 1.25;

    /// <summary>Draws the document in the font and size the user chose, in the editor and the preview alike.</summary>
    private void ApplyDocumentFont()
    {
        var settings = _workspace.Settings;
        var family = AppFonts.Document(settings.EditorFont, Loc.Culture);
        _viewer.CjkFontFamily = AppFonts.Cjk(Loc.Culture);
        _editor.CodeFontFamily = family;
        // Code keeps a monospaced font when the prose is in a proportional one.
        _editor.MonospaceFontFamily = AppFonts.Code;
        Avalonia.Controls.Documents.TextElement.SetFontSize(_editor, settings.EditorFontSize);
        Avalonia.Controls.Documents.TextElement.SetFontFamily(_viewer, family);
        Avalonia.Controls.Documents.TextElement.SetFontSize(_viewer, settings.EditorFontSize);
    }

    public void OnSettingsChanged()
    {
        ApplyDocumentFont();
        _aiText.Show();
        _ = _chatPanel.UpdateModelAsync();
        if (_workspace.Settings.AutoSave)
        {
            ScheduleAutoSave();
        }
        else
        {
            _autoSave.Cancel();
        }
        UpdateTitle();
        UpdateStatus();
    }

    private void UpdateTitle()
    {
        var name = _document.DisplayName;
        // Changes that auto save writes in a moment are not shown as unsaved.
        var edited = _document.IsDirty && !CanAutoSave;
        var title = edited ? Loc.F(nameof(Strings.Document_EditedTitle), name) : name;
        Title = OperatingSystem.IsMacOS() ? title : $"{title} - Polhem MD";
        _titleText.Text = name;
        ToolTip.SetTip(_titleText, _document.Path ?? _document.Address?.ToString());
        _editedDot.IsVisible = edited;
        UpdateGitHubBar();
    }

    /// <summary>The status bar's left side says only what needs the user's attention; the counts are always there.</summary>
    private void UpdateStatus()
    {
        _status.Text = _error
            ?? (_document.IsMissingOnDisk ? Loc.T(nameof(Strings.Status_Missing)) : null);
        var text = _document.Text;
        _counts.Text = Loc.F(nameof(Strings.Status_Counts), TextStatistics.CountWords(text), text.Length);
    }

    public void Dispose()
    {
        _fileWatcher?.Dispose();
        _fileWatcher = null;
        _sidebar.Dispose();
        _gitHubPanel.Dispose();
        _autoSave.Dispose();
    }


    private static T Divider<T>(T control, AvaloniaProperty property)
        where T : Control => AppTheme.Bind(control, property, AppTheme.Divider);
}
