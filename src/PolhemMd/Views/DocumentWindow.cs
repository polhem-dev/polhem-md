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

namespace PolhemMd.Views;

/// <summary>
/// A window with one Markdown document: the folder sidebar, the editor and the preview side by side, and a status bar.
/// </summary>
internal sealed class DocumentWindow : Window, IDocumentHost, IDisposable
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
        var editorArea = new DockPanel();
        DockPanel.SetDock(_review.Bar, Dock.Top);
        editorArea.Children.Add(_review.Bar);
        editorArea.Children.Add(new Panel { Children = { _editor, overlay } });
        _editorArea = editorArea;

        _chatPanel = new ChatPanel(workspace, this);

        _panes = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,*,Auto,360") };
        _panes.Children.Add(editorArea);
        var paneSplitter = new GridSplitter { ResizeDirection = GridResizeDirection.Columns, Width = 1, Background = DividerBrush() };
        Grid.SetColumn(paneSplitter, 1);
        _panes.Children.Add(paneSplitter);
        Grid.SetColumn(_viewerScroll, 2);
        _panes.Children.Add(_viewerScroll);
        var chatSplitter = new GridSplitter { ResizeDirection = GridResizeDirection.Columns, Width = 1, Background = DividerBrush() };
        Grid.SetColumn(chatSplitter, 3);
        _panes.Children.Add(chatSplitter);
        Grid.SetColumn(_chatPanel, 4);
        _panes.Children.Add(_chatPanel);

        _body = new Grid { ColumnDefinitions = new ColumnDefinitions("240,Auto,*") };
        _body.Children.Add(_sidebar);
        var sidebarSplitter = new GridSplitter { ResizeDirection = GridResizeDirection.Columns, Width = 1, Background = DividerBrush() };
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
        var toolbarBorder = new Border { Child = toolbar, BorderBrush = DividerBrush(), BorderThickness = new Thickness(0, 0, 0, 1) };
        DockPanel.SetDock(toolbarBorder, Dock.Top);
        root.Children.Add(toolbarBorder);
        var statusBorder = new Border { Child = statusBar, BorderBrush = DividerBrush(), BorderThickness = new Thickness(0, 1, 0, 0) };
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

    string IDocumentHost.Text => _editor.Markdown ?? string.Empty;

    (int Start, int Length) IDocumentHost.Selection => (_editor.SelectionStart, _editor.SelectionLength);

    string IDocumentHost.DocumentName => _document.DisplayName;

    void IDocumentHost.ShowProposedEdits(EditPlan plan)
    {
        if (_viewMode == ViewMode.PreviewOnly)
        {
            SetViewMode(ViewMode.Split);
        }
        _review.Show(plan);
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

    public async Task LoadFileAsync(string path)
    {
        MarkdownDocument document;
        try
        {
            document = MarkdownDocument.Load(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await MessageDialog.ShowAsync(this, "Cannot Open the File", $"{Path.GetFileName(path)} could not be read.\n\n{ex.Message}", "OK");
            return;
        }
        SetDocument(document);
    }

    public async Task OpenAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open",
            AllowMultiple = true,
            FileTypeFilter = [s_markdownFiles, FilePickerFileTypes.All],
        });
        foreach (var file in files)
        {
            if (file.TryGetLocalPath() is { } path)
            {
                await _workspace.OpenFileAsync(path, this);
            }
        }
    }

    public async Task OpenFolderAsync()
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Open Folder" });
        if (folders is [var folder, ..] && folder.TryGetLocalPath() is { } path)
        {
            _sidebar.ShowFolder(path);
            _showSidebar = true;
            ApplySidebar();
            _workspace.Settings.LastFolder = path;
            _workspace.Settings.ShowSidebar = true;
            _workspace.SaveSettings();
        }
    }

    /// <summary>Saves to the document's file, or asks for one when it has none. Returns whether it was saved.</summary>
    public async Task<bool> SaveAsync()
    {
        if (_document.Path is null)
        {
            return await SaveAsAsync();
        }
        return await TrySaveAsync(() => _document.Save());
    }

    public async Task<bool> SaveAsAsync()
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save As",
            SuggestedFileName = _document.Path is null ? "Untitled.md" : Path.GetFileName(_document.Path),
            DefaultExtension = "md",
            FileTypeChoices = [s_markdownFiles],
            ShowOverwritePrompt = true,
        });
        if (file?.TryGetLocalPath() is not { } path)
        {
            return false;
        }
        if (_workspace.FindWindow(Path.GetFullPath(path)) is { } other && other != this)
        {
            await MessageDialog.ShowAsync(this, "File Is Open", $"{Path.GetFileName(path)} is open in another window. Close it there first.", "OK");
            return false;
        }
        if (!await TrySaveAsync(() => _document.SaveAs(path)))
        {
            return false;
        }
        WatchFile();
        UpdateViewerBase();
        return true;
    }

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

    private void SetDocument(MarkdownDocument document)
    {
        _autoSave.Cancel();
        _review.Clear();
        // The conversation belongs to the document, so a document that takes the window starts a new one.
        _chatPanel.Reset();
        _document = document;
        _error = null;
        _loadingText = true;
        _editor.Markdown = document.Text;
        _loadingText = false;
        _viewer.Markdown = document.Text;
        _editor.CaretOffset = 0;
        _editor.ScrollToSourceOffset(0);
        _viewerScroll.Offset = default;
        UpdateViewerBase();
        WatchFile();
        _sidebar.Highlight(document.Path);
        UpdateTitle();
        UpdateStatus();
    }

    private void OnTextEdited()
    {
        if (_loadingText)
        {
            return;
        }
        _document.Text = _editor.Markdown ?? string.Empty;
        ScheduleAutoSave();
        UpdateTitle();
        UpdateStatus();
    }

    private bool CanAutoSave => _workspace.Settings.AutoSave && _document.Path is not null && !_document.IsMissingOnDisk;

    private void ScheduleAutoSave()
    {
        if (CanAutoSave && _document.IsDirty)
        {
            _autoSave.Trigger();
        }
    }

    private void FlushAutoSave()
    {
        if (_autoSave.IsPending || (CanAutoSave && _document.IsDirty))
        {
            _autoSave.Cancel();
            AutoSaveNow();
        }
    }

    private void AutoSaveNow()
    {
        if (!CanAutoSave || !_document.IsDirty)
        {
            return;
        }
        try
        {
            _document.Save();
            _error = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _error = $"Auto save failed: {ex.Message}";
        }
        UpdateTitle();
        UpdateStatus();
    }

    private async Task<bool> TrySaveAsync(Action save)
    {
        _autoSave.Cancel();
        try
        {
            save();
            _error = null;
            UpdateTitle();
            UpdateStatus();
            _sidebar.Highlight(_document.Path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await MessageDialog.ShowAsync(this, "Cannot Save", ex.Message, "OK");
            return false;
        }
    }

    private void WatchFile()
    {
        _fileWatcher?.Dispose();
        _fileWatcher = null;
        if (_document.Path is { } path && Directory.Exists(Path.GetDirectoryName(path)))
        {
            _fileWatcher = FileChangeWatcher.ForFile(path, () => Workspace.Post(() => _ = OnFileChangedOnDiskAsync()));
        }
    }

    private async Task OnFileChangedOnDiskAsync()
    {
        if (_askingAboutDiskChange)
        {
            return;
        }
        switch (_document.CheckDisk())
        {
            case DiskState.Missing:
                _autoSave.Cancel();
                UpdateStatus();
                break;

            case DiskState.Changed when !_document.IsDirty:
                _document.AcceptDiskChange();
                ShowReloadedText();
                break;

            case DiskState.Changed:
                _askingAboutDiskChange = true;
                _autoSave.Cancel();
                var choice = await MessageDialog.ShowAsync(
                    this,
                    "File Changed on Disk",
                    $"{_document.DisplayName} was changed by another program, and this window has edits that are not saved.",
                    "Reload from Disk",
                    "Keep My Version");
                _askingAboutDiskChange = false;
                if (choice == 0)
                {
                    _document.AcceptDiskChange();
                    ShowReloadedText();
                }
                else
                {
                    _document.KeepOwnVersion();
                    ScheduleAutoSave();
                }
                break;

            default:
                UpdateStatus();
                break;
        }
        UpdateTitle();
    }

    private void ShowReloadedText()
    {
        var caret = _editor.CaretOffset;
        var top = _editor.FirstVisibleSourceOffset;
        _loadingText = true;
        _editor.Markdown = _document.Text;
        _loadingText = false;
        _viewer.Markdown = _document.Text;
        _editor.CaretOffset = Math.Min(caret, _document.Text.Length);
        _editor.ScrollToSourceOffset(Math.Min(top, _document.Text.Length));
        UpdateStatus();
    }

    private async Task OpenFromSidebarAsync(string path)
    {
        if (_document.Path is { } current && Workspace.PathsEqual(current, path))
        {
            return;
        }
        if (_workspace.FindWindow(path) is { } open)
        {
            open.Activate();
            return;
        }
        // A document that has a file is saved before another takes the window; a new one with text keeps its window.
        if (_document.Path is null && !IsBlank)
        {
            await _workspace.OpenFileAsync(path, null);
            return;
        }
        if (_document.IsDirty && !await SaveAsync())
        {
            return;
        }
        await LoadFileAsync(path);
    }

    private void OnLinkActivated(object? sender, MarkdownLinkActivatedEventArgs e)
    {
        if (e.Uri is { IsFile: true } uri && DocumentFile.IsMarkdownFile(uri.LocalPath) && File.Exists(uri.LocalPath))
        {
            e.Handled = true;
            _ = _workspace.OpenFileAsync(uri.LocalPath, null);
        }
    }

    private void UpdateViewerBase()
    {
        var options = new MarkdownOptions();
        if (_document.Path is { } path && Path.GetDirectoryName(path) is { } directory)
        {
            options.BaseUri = new Uri(Path.EndsInDirectorySeparator(directory) ? directory : directory + Path.DirectorySeparatorChar);
            options.AllowedImageSchemes.Add("file");
        }
        _viewer.Options = options;
    }

    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_closeConfirmed)
        {
            return;
        }
        if (CanAutoSave && _document.IsDirty)
        {
            AutoSaveNow();
        }
        if (!_document.IsDirty)
        {
            return;
        }

        e.Cancel = true;
        var choice = await MessageDialog.ShowAsync(
            this,
            "Save Changes?",
            $"Do you want to save the changes to {_document.DisplayName}?",
            "Save",
            "Don't Save",
            "Cancel");
        if (choice == 0 && !await SaveAsync())
        {
            return;
        }
        if (choice is 0 or 1)
        {
            _closeConfirmed = true;
            Close();
        }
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

    private static SolidColorBrush DividerBrush() => new SolidColorBrush(Color.FromArgb(0x30, 0x80, 0x80, 0x80));
}
