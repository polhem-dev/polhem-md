using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Polhem.Markdown;
using Polhem.Markdown.Avalonia;
using PolhemMd.AI;
using PolhemMd.Documents;
using PolhemMd.Settings;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// A window with one Markdown document: the folder sidebar, the editor and the preview side by side, and a status bar.
/// </summary>
internal sealed partial class DocumentWindow : Window, IDocumentHost, IDisposable
{
    internal const string CjkFonts = "PingFang TC, PingFang SC, Hiragino Sans, Microsoft JhengHei UI, Microsoft YaHei UI, Yu Gothic UI, Noto Sans CJK TC, Noto Sans CJK SC";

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
    private readonly FolderSidebar _sidebar;
    private readonly Grid _body;
    private readonly Grid _panes;
    private readonly Control _editorArea;
    private readonly TextBlock _status;
    private readonly TextBlock _counts;
    private readonly ToggleButton _sidebarButton;
    private readonly Dictionary<ViewMode, ToggleButton> _viewButtons = [];
    private readonly Debouncer _autoSave;
    private readonly EditReview _review;
    private readonly InlineAssist _inline;
    private readonly AiTextMarks _aiText;
    private readonly ChatPanel _chatPanel;
    private readonly ToggleButton _chatButton;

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

        _autoSave = new Debouncer(s_autoSaveDelay, () => Workspace.Post(AutoSaveNow));

        _editor = new MarkdownEditor { WordWrap = true };
        _viewer = new MarkdownViewer { CjkFontFamily = new FontFamily(CjkFonts), ZoomImages = true };
        _viewer.LinkActivated += OnLinkActivated;
        _viewerScroll = new ScrollViewer
        {
            Content = new Border { Padding = new Thickness(24, 16, 24, 32), Child = _viewer },
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
        _ = new SourceSync(_editor, _viewer, _viewerScroll);
        _editor.PropertyChanged += (_, e) =>
        {
            if (e.Property == MarkdownEditor.MarkdownProperty)
            {
                OnTextEdited();
            }
        };

        _sidebar = new FolderSidebar();
        _sidebar.FileActivated += (_, path) => _ = OpenFromSidebarAsync(path);
        _sidebar.OpenFolderRequested += (_, _) => _ = OpenFolderAsync();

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
        var editWithAi = new MenuItem { Header = "Edit with AI…", InputGesture = Shortcuts.Command(Avalonia.Input.Key.J) };
        editWithAi.Click += (_, _) => EditWithAi();
        _editor.ContextMenu = new ContextMenu { Items = { editWithAi } };
        var editorArea = new DockPanel();
        DockPanel.SetDock(_review.Bar, Dock.Top);
        editorArea.Children.Add(_review.Bar);
        editorArea.Children.Add(new Panel { Children = { _editor, overlay } });
        _editorArea = editorArea;

        _chatPanel = new ChatPanel(workspace, this);
        _sidebar.IncludedChanged += (_, _) => _chatPanel.ShowReferences(OtherIncludedFiles());

        _panes = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,*,Auto,360") };
        _panes.Children.Add(editorArea);
        var paneSplitter = Divider(new GridSplitter { ResizeDirection = GridResizeDirection.Columns, Width = 1 }, Panel.BackgroundProperty);
        Grid.SetColumn(paneSplitter, 1);
        _panes.Children.Add(paneSplitter);
        Grid.SetColumn(_viewerScroll, 2);
        _panes.Children.Add(_viewerScroll);
        var chatSplitter = Divider(new GridSplitter { ResizeDirection = GridResizeDirection.Columns, Width = 1 }, Panel.BackgroundProperty);
        Grid.SetColumn(chatSplitter, 3);
        _panes.Children.Add(chatSplitter);
        Grid.SetColumn(_chatPanel, 4);
        _panes.Children.Add(_chatPanel);

        _body = new Grid { ColumnDefinitions = new ColumnDefinitions("240,Auto,*") };
        _body.Children.Add(_sidebar);
        var sidebarSplitter = Divider(new GridSplitter { ResizeDirection = GridResizeDirection.Columns, Width = 1 }, Panel.BackgroundProperty);
        Grid.SetColumn(sidebarSplitter, 1);
        _body.Children.Add(sidebarSplitter);
        Grid.SetColumn(_panes, 2);
        _body.Children.Add(_panes);

        _sidebarButton = new ToggleButton { Content = "Sidebar", Padding = new Thickness(10, 3) };
        ToolTip.SetTip(_sidebarButton, $"Show or hide the folder sidebar ({GestureText(Shortcuts.Command(Avalonia.Input.Key.L, shift: true))})");
        _sidebarButton.Click += (_, _) => ToggleSidebar();

        var viewButtons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        foreach (var (mode, label, key) in new[]
        {
            (ViewMode.EditorOnly, "Editor", Avalonia.Input.Key.D1),
            (ViewMode.Split, "Split", Avalonia.Input.Key.D2),
            (ViewMode.PreviewOnly, "Preview", Avalonia.Input.Key.D3),
        })
        {
            var button = new ToggleButton { Content = label, Padding = new Thickness(10, 3) };
            ToolTip.SetTip(button, GestureText(Shortcuts.Command(key)));
            button.Click += (_, _) => SetViewMode(mode);
            _viewButtons[mode] = button;
            viewButtons.Children.Add(button);
        }

        var settingsButton = new Button { Content = "Settings", Padding = new Thickness(10, 3) };
        settingsButton.Click += (_, _) => _workspace.ShowSettings(this);
        _chatButton = new ToggleButton { Content = "AI Chat", Padding = new Thickness(10, 3), Margin = new Thickness(0, 0, 6, 0) };
        ToolTip.SetTip(_chatButton, $"Show or hide the AI chat ({GestureText(Shortcuts.Command(Avalonia.Input.Key.J, shift: true))})");
        _chatButton.Click += (_, _) => ToggleChat();

        var toolbar = new DockPanel { Margin = new Thickness(8, 6), LastChildFill = false };
        DockPanel.SetDock(_sidebarButton, Dock.Left);
        DockPanel.SetDock(settingsButton, Dock.Right);
        toolbar.Children.Add(_sidebarButton);
        toolbar.Children.Add(settingsButton);
        DockPanel.SetDock(_chatButton, Dock.Right);
        toolbar.Children.Add(_chatButton);
        viewButtons.Margin = new Thickness(12, 0, 0, 0);
        DockPanel.SetDock(viewButtons, Dock.Left);
        toolbar.Children.Add(viewButtons);

        _status = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        _counts = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        var statusBar = new DockPanel { Margin = new Thickness(10, 3) };
        DockPanel.SetDock(_counts, Dock.Right);
        statusBar.Children.Add(_counts);
        statusBar.Children.Add(_status);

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
        var toolbarBorder = Divider(new Border { Child = toolbar, BorderThickness = new Thickness(0, 0, 0, 1) }, Border.BorderBrushProperty);
        DockPanel.SetDock(toolbarBorder, Dock.Top);
        root.Children.Add(toolbarBorder);
        var statusBorder = Divider(new Border { Child = statusBar, BorderThickness = new Thickness(0, 1, 0, 0) }, Border.BorderBrushProperty);
        DockPanel.SetDock(statusBorder, Dock.Bottom);
        root.Children.Add(statusBorder);
        root.Children.Add(_body);
        Content = root;

        _showSidebar = workspace.Settings.ShowSidebar;
        _showChat = workspace.Settings.ShowChat;
        SetViewMode(workspace.Settings.ViewMode);
        ApplySidebar();
        ApplyChat();
        UpdateTitle();
        UpdateStatus();

        Deactivated += (_, _) => FlushAutoSave();
        Closing += OnClosing;
        Closed += (_, _) => Dispose();
    }

    /// <summary>The document's file, or <see langword="null"/> while it has never been saved.</summary>
    public string? DocumentPath => _document.Path;

    /// <summary>Whether the window holds only a new document that nothing was typed into, so a file can take its place.</summary>
    public bool IsBlank => _document.Path is null && _document.Text.Length == 0;

    internal MarkdownDocument Document => _document;

    internal ViewMode ViewMode => _viewMode;

    internal EditReview Review => _review;

    internal ChatPanel ChatPanel => _chatPanel;

    internal InlineAssist Inline => _inline;

    internal FolderSidebar Sidebar => _sidebar;

    internal AiTextMarks AiText => _aiText;

    internal MarkdownEditor Editor => _editor;

    string IDocumentHost.Text => _editor.Markdown ?? string.Empty;

    (int Start, int Length) IDocumentHost.Selection => (_editor.SelectionStart, _editor.SelectionLength);

    string IDocumentHost.DocumentName => _document.DisplayName;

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
    }

    public void ShowFolder(string folder) => _sidebar.ShowFolder(folder);

    public void SetViewMode(ViewMode mode)
    {
        _viewMode = mode;
        var columns = _panes.ColumnDefinitions;
        columns[0].Width = mode == ViewMode.PreviewOnly ? new GridLength(0) : GridLength.Star;
        columns[2].Width = mode == ViewMode.EditorOnly ? new GridLength(0) : GridLength.Star;
        _editorArea.IsVisible = mode != ViewMode.PreviewOnly;
        _viewerScroll.IsVisible = mode != ViewMode.EditorOnly;
        _panes.Children[1].IsVisible = mode == ViewMode.Split;
        foreach (var (buttonMode, button) in _viewButtons)
        {
            button.IsChecked = buttonMode == mode;
        }
        if (_workspace.Settings.ViewMode != mode)
        {
            _workspace.Settings.ViewMode = mode;
            _workspace.SaveSettings();
        }
    }

    public void ToggleSidebar()
    {
        _showSidebar = !_showSidebar;
        ApplySidebar();
        _workspace.Settings.ShowSidebar = _showSidebar;
        _workspace.SaveSettings();
    }

    /// <summary>Called when the settings change, from this window or another.</summary>
    public void OnSettingsChanged()
    {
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

    private void ApplySidebar()
    {
        _body.ColumnDefinitions[0].Width = _showSidebar ? new GridLength(Math.Max(_sidebar.Bounds.Width, 240)) : new GridLength(0);
        _sidebar.IsVisible = _showSidebar;
        _body.Children[1].IsVisible = _showSidebar;
        _sidebarButton.IsChecked = _showSidebar;
    }

    private void UpdateTitle()
    {
        var name = _document.DisplayName;
        var edited = _document.IsDirty && !CanAutoSave ? " — Edited" : string.Empty;
        Title = OperatingSystem.IsMacOS() ? name + edited : $"{name}{edited} - Polhem MD";
    }

    private void UpdateStatus()
    {
        _status.Text = _error
            ?? (_document.IsMissingOnDisk ? "The file was moved or deleted. Save to write it again."
            : _document.Path is null ? (_document.IsDirty ? "Not saved" : "New document")
            : _document.IsDirty ? (CanAutoSave ? "Saving…" : "Edited")
            : "Saved");
        ToolTip.SetTip(_status, _document.Path);
        var text = _document.Text;
        _counts.Text = $"{TextStatistics.CountWords(text):N0} words  {text.Length:N0} characters";
    }

    public void Dispose()
    {
        _fileWatcher?.Dispose();
        _fileWatcher = null;
        _sidebar.Dispose();
        _autoSave.Dispose();
    }

    private static string GestureText(Avalonia.Input.KeyGesture gesture) =>
        gesture.ToString("p", null);


    private static T Divider<T>(T control, AvaloniaProperty property)
        where T : Control => AppTheme.Bind(control, property, AppTheme.Divider);
}
