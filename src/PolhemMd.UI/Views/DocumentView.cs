using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Polhem.Markdown.Avalonia;
using PolhemMd.AI;
using PolhemMd.Documents;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// One Markdown document and what shows it: the editor and the preview side by side, the bars above the preview, and the
/// AI's proposed edits and command card over the editor. The <see cref="IDocumentFrame"/> it is in holds the frame around
/// it: the sidebar, the toolbar, the status bar and the AI chat.
/// </summary>
internal sealed partial class DocumentView : UserControl, IDocumentHost, IDisposable
{
    private static readonly TimeSpan s_autoSaveDelay = TimeSpan.FromSeconds(1);

    /// <summary>The Markdown files, for the pickers that open and save them.</summary>
    internal static readonly FilePickerFileType MarkdownFiles = new("Markdown")
    {
        Patterns = [.. DocumentFile.MarkdownExtensions.Select(e => "*" + e)],
        AppleUniformTypeIdentifiers = ["net.daringfireball.markdown", "public.plain-text"],
        MimeTypes = ["text/markdown"],
    };

    /// <summary>The editor's line height, as a multiple of the font's: the package's suggestion for prose.</summary>
    private const double ProseLineSpacing = 1.25;

    private readonly AppSessionBase _appSession;
    private readonly IDocumentFrame _window;
    private readonly MarkdownEditor _editor;
    private readonly MarkdownViewer _viewer;
    private readonly ScrollViewer _viewerScroll;
    private readonly Border _viewerColumn;
    private readonly MarkdownReader _reader;
    private readonly Panel _preview;
    private readonly Panel _previewContent;
    private readonly Control _welcome;
    private readonly Grid _panes;
    private readonly Panel _root;
    private readonly Control _editorArea;
    private readonly Debouncer _autoSave;
    private readonly Debouncer _driveUploadTimer;
    private readonly EditReview _review;
    private readonly InlineAssist _inline;
    private readonly AiTextMarks _aiText;

    private MarkdownDocument _document = MarkdownDocument.CreateUntitled();
    private FileChangeWatcher? _fileWatcher;
    private bool _loadingText;
    private bool _askingAboutDiskChange;
    private bool _splitPreview;
    private bool _isPreview;
    private readonly IconToggleButton _splitButton;

    // Whether the latest click in the preview held the command key, which opens a linked document in a new tab.
    private bool _linkInNewTab;
    private string? _error;

    public DocumentView(AppSessionBase appSession, IDocumentFrame window)
    {
        _appSession = appSession;
        _window = window;

        // NOTE: the debouncer and the file watchers report on timer threads, so they post to the dispatcher this view
        // was made on. Looking up `Dispatcher.UIThread` there instead would, while no UI thread is set, as between two
        // headless tests, make the timer thread the UI thread.
        _autoSave = new Debouncer(s_autoSaveDelay, () => Dispatcher.Post(AutoSaveNow));
        _driveUploadTimer = new Debouncer(DriveUploadDelay, () => Dispatcher.Post(() => _ = UploadToDriveAsync(quiet: true)));

        // The Edit menu's Find and Replace take the find keys, so the editor leaves them to it.
        _editor = new MarkdownEditor { WordWrap = true, ShowToolbar = appSession.Settings.ShowFormattingBar, HandleFindShortcuts = false, LineSpacing = ProseLineSpacing };
        // The toolbar's undo and redo are disabled until there is a step to take, and the theme fills a disabled button
        // with gray; the other toolbar buttons have no fill, so neither do these.
        _editor.Resources["ButtonBackgroundDisabled"] = Brushes.Transparent;
        _editor.Resources["ButtonBorderBrushDisabled"] = Brushes.Transparent;
        _viewer = new MarkdownViewer { CjkFontFamily = AppFonts.Cjk(CultureInfo.CurrentUICulture), CodeFontFamily = AppFonts.Code, ZoomImages = true };
        PreviewLayout.Apply(_viewer);
        _viewer.LinkActivated += OnLinkActivated;
        // The preview's text stays in a column of a comfortable reading width, centred in a wide pane. The column takes
        // that width however short the text is (Stretch, not Center, which would shrink it to the text), so the text always
        // starts at the same left edge.
        _viewerColumn = new Border
        {
            Padding = PreviewColumn.TextPadding,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Child = _viewer,
        };
        _viewerScroll = new ScrollViewer { Content = _viewerColumn, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        _reader = CreateReader();
        _previewContent = new Panel { Children = { _viewerScroll, _reader } };
        _previewContent.AddHandler(
            Avalonia.Input.InputElement.PointerPressedEvent,
            (_, e) => _linkInNewTab = e.KeyModifiers.HasFlag(Shortcuts.CommandModifier()),
            Avalonia.Interactivity.RoutingStrategies.Tunnel,
            handledEventsToo: true);
        _welcome = CreateWelcome();
        var loadingBar = CreateLoadingBar();
        DockPanel.SetDock(loadingBar, Dock.Top);
        var imagesBar = CreateImagesBar();
        DockPanel.SetDock(imagesBar, Dock.Top);
        var accessBar = CreateAccessBar();
        DockPanel.SetDock(accessBar, Dock.Top);
        _preview = new DockPanel { Children = { loadingBar, imagesBar, accessBar, new Panel { Children = { _previewContent, _welcome } } } };
        _ = new SourceSync(_editor, _viewer, _viewerScroll);
        AcceptImages();
        // A blank document shows images too, once text is typed or pasted into it.
        UpdatePreviewImageLoader();
        _editor.PropertyChanged += (_, e) =>
        {
            if (e.Property == MarkdownEditor.MarkdownProperty)
            {
                OnTextEdited();
            }
        };

        var overlay = new Canvas();
        _review = new EditReview(_editor, overlay);
        _inline = new InlineAssist(appSession, _editor, overlay, () => _document.DisplayName, () => _document.Drive is not null);
        _aiText = new AiTextMarks(_editor, () => _appSession.Settings.MarkAiText);
        _review.Applied += (_, ranges) =>
        {
            foreach (var (start, length) in ranges)
            {
                _aiText.Add(start, length);
            }
        };
        _inline.Applied += (_, range) => _aiText.Add(range.Start, range.Length);
        _editor.ContextMenu = EditorMenu();
        var editorArea = new DockPanel();
        DockPanel.SetDock(_review.Bar, Dock.Top);
        editorArea.Children.Add(_review.Bar);
        editorArea.Children.Add(new Panel { Children = { _editor, overlay } });
        _editorArea = editorArea;

        _splitPreview = appSession.Settings.SplitPreview;
        // The tab's own choice of the preview beside the editor, at the top right of what the tab shows.
        _splitButton = new IconToggleButton(AppIcons.Columns2, nameof(Strings.View_SplitPreview), Shortcuts.SplitPreview)
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, AppTheme.Space1, AppTheme.Space2, 0),
        };
        _splitButton.Click += (_, _) => ToggleSplitPreview();
        _panes = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,*") };
        _panes.Children.Add(editorArea);
        var paneSplitter = AppTheme.PaneSplitter();
        Grid.SetColumn(paneSplitter, 1);
        _panes.Children.Add(paneSplitter);
        Grid.SetColumn(_preview, 2);
        _panes.Children.Add(_preview);
        var restoredBar = CreateRestoredBar();
        DockPanel.SetDock(restoredBar, Dock.Top);
        _root = new DockPanel { Children = { restoredBar, new Panel { Children = { _panes, _splitButton } } } };
        Content = _root;

        // The texts set in code, rather than bound, are set again in the new language.
        Loc.Follow(this, () =>
        {
            ApplyDocumentFont();
            _editor.ToolbarLabels = PackageTexts.ToolbarLabels();
            _editor.ToolbarMoreLabel = Loc.T(nameof(Strings.Md_More));
            _editor.FindBarLabels = PackageTexts.FindBarLabels();
            _viewer.FindBarLabels = PackageTexts.FindBarLabels();
            _viewer.FrontMatterMoreLabel = Loc.T(nameof(Strings.Viewer_FrontMatterMore));
        });
    }

    /// <summary>The document's file, or <see langword="null"/> while it has never been saved.</summary>
    public string? DocumentPath => _document.Path;

    /// <summary>Whether the view holds only a new document that nothing was typed into, so a file can take its place.</summary>
    public bool IsBlank => _document.Path is null && _document.Address is null && _document.Drive is null && _document.Stored is null && _document.Text.Length == 0;

    /// <summary>
    /// Whether the tab is the window's preview tab, its name in italics: one a click in the sidebar or on a link opened,
    /// whose place the next such click takes. Editing its text, or a double click on its name or its file, keeps it.
    /// </summary>
    internal bool IsPreview
    {
        get => _isPreview;
        set
        {
            if (_isPreview != value)
            {
                _isPreview = value;
                ShowState();
            }
        }
    }

    internal MarkdownDocument Document => _document;

    /// <summary>What went wrong with the document that the status bar shows, or <see langword="null"/>.</summary>
    internal string? Error => _error;

    /// <summary>Whether the document has changes that auto save does not write in a moment, which the window marks.</summary>
    internal bool ShowsUnsavedChanges => _document.IsDirty && !CanAutoSave;

    internal EditReview Review => _review;

    internal InlineAssist Inline => _inline;

    internal AiTextMarks AiText => _aiText;

    internal MarkdownEditor Editor => _editor;

    internal MarkdownViewer Viewer => _viewer;

    string IDocumentHost.Text => _editor.Markdown ?? string.Empty;

    (int Start, int Length) IDocumentHost.Selection => (_editor.SelectionStart, _editor.SelectionLength);

    string IDocumentHost.DocumentName => _document.DisplayName;

    bool IDocumentHost.IsReadOnly => _document.IsReadOnly;

    bool IDocumentHost.IsReading => _window.Mode == DocumentMode.Read;

    bool IDocumentHost.IsOnGoogleDrive => _document.Drive is not null;

    IReadOnlyList<ReferenceDocument> IDocumentHost.ReferenceDocuments()
    {
        var documents = new List<ReferenceDocument>();
        foreach (var path in OtherIncludedFiles())
        {
            // A document open in a window is sent as the user has it there, edits not yet saved included.
            if (_appSession.FindDocument(path) is { } open)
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

    /// <summary>The files included in the chat from the sidebar, other than this document.</summary>
    internal List<string> OtherIncludedFiles() =>
        [.. _window.Sidebar.IncludedFiles.Where(p => _document.Path is not { } own || !FilePaths.AreEqual(p, own))];

    void IDocumentHost.ShowProposedEdits(EditPlan plan)
    {
        ShowEditor();
        _review.Show(plan);
    }

    /// <summary>Opens the AI command card on the selection, or on the paragraph at the caret.</summary>
    /// <param name="touch">Whether a touch opened it, so the card leaves out the hints about keys.</param>
    public void EditWithAi(bool touch = false)
    {
        ShowEditor();
        _inline.Open(touch);
    }

    /// <summary>
    /// The editor's context menu: Edit with AI, then the clipboard commands, which paste images as the Edit menu does, then
    /// the selection commands.
    /// </summary>
    private ContextMenu EditorMenu()
    {
        MenuItem Item(string name, Action click, KeyGesture gesture)
        {
            var item = LocBindings.Bind(new MenuItem { InputGesture = gesture }, HeaderedSelectingItemsControl.HeaderProperty, name);
            item.Click += (_, _) => click();
            return item;
        }
        return new ContextMenu
        {
            Items =
            {
                Item(nameof(Strings.MenuItem_EditWithAi), () => EditWithAi(), Shortcuts.Command(Key.J)),
                new Separator(),
                Item(nameof(Strings.MenuItem_Cut), _editor.Cut, Shortcuts.Command(Key.X)),
                Item(nameof(Strings.MenuItem_Copy), _editor.Copy, Shortcuts.Command(Key.C)),
                Item(nameof(Strings.MenuItem_Paste), () => _ = PasteAsync(), Shortcuts.Command(Key.V)),
                new Separator(),
                Item(nameof(Strings.MenuItem_SelectAll), _editor.SelectAll, Shortcuts.Command(Key.A)),
                Item(nameof(Strings.MenuItem_ExpandSelection), _editor.ExpandSelection, Shortcuts.ExpandSelection),
                Item(nameof(Strings.MenuItem_ShrinkSelection), _editor.ShrinkSelection, Shortcuts.ShrinkSelection),
            },
        };
    }

    /// <summary>Switches the window to Edit when it is in Read, for something to be done in the editor.</summary>
    internal void ShowEditor()
    {
        if (_window.Mode == DocumentMode.Read)
        {
            _window.SetMode(DocumentMode.Edit);
        }
    }

    /// <summary>Puts the caret in the editor once it is laid out.</summary>
    /// <summary>The frame the view is in: its window on the desktop.</summary>
    internal IDocumentFrame Frame => _window;

    /// <summary>Selects the document in the sidebar, while its tab is the one shown.</summary>
    private void HighlightInSidebar()
    {
        if (_window.ActiveDocument == this)
        {
            _window.HighlightInSidebar(_document);
        }
    }

    internal void FocusEditor() => Dispatcher.UIThread.Post(() => _editor.Focus(), DispatcherPriority.Loaded);

    /// <summary>Whether the tab shows the preview beside the editor in Edit.</summary>
    internal bool SplitPreview => _splitPreview;

    /// <summary>Whether the editor shows; for tests.</summary>
    internal bool ShowsEditor => _editorArea.IsVisible;

    /// <summary>Whether the rendered text shows, alone in Read or beside the editor in Edit; for tests.</summary>
    internal bool ShowsPreview => _preview.IsVisible;

    /// <summary>Whether the split button floating over the view shows; for tests.</summary>
    internal bool ShowsOwnSplitButton => _splitButton.IsVisible;

    /// <summary>Shows the preview beside the editor or not, as the tab did before, without changing the choice for new tabs.</summary>
    internal void RestoreSplitPreview(bool splitPreview)
    {
        _splitPreview = splitPreview;
        ApplyMode(_window.Mode);
    }

    /// <summary>
    /// Shows the preview beside the editor, or hides it, in this tab only, and remembers the choice for new tabs.
    /// </summary>
    public void ToggleSplitPreview()
    {
        _splitPreview = !_splitPreview;
        _appSession.Settings.SplitPreview = _splitPreview;
        _appSession.SaveSettings();
        ApplyMode(_window.Mode);
        _window.OnSplitPreviewChanged();
    }

    /// <summary>
    /// Shows the document as the window's mode says: in Read the reader alone, and in Edit the editor, with the preview
    /// beside it when the tab asks for it and the frame has room for it.
    /// </summary>
    internal void ApplyMode(DocumentMode mode)
    {
        // The start page shows the welcome alone, as Read does (polhem-dev/polhem-md#310).
        _laidOutAsStart = ShowsStartPage;
        var read = mode == DocumentMode.Read || _laidOutAsStart;
        // A frame too narrow for two columns shows the editor alone, keeping the choice for when it is wide again.
        var split = _splitPreview && _window.CanSplitPreview;
        var showPreview = read || split;
        var columns = _panes.ColumnDefinitions;
        columns[0].Width = read ? new GridLength(0) : GridLength.Star;
        columns[2].Width = showPreview ? GridLength.Star : new GridLength(0);
        _editorArea.IsVisible = !read;
        _preview.IsVisible = showPreview;
        ShowPreviewIn(read ? _reader : _viewerScroll);
        UpdateWelcome();
        _panes.Children[1].IsVisible = !read && split;
        _splitButton.IsVisible = mode == DocumentMode.Edit && !_laidOutAsStart && !_window.ShowsSplitButton;
        _splitButton.IsChecked = _splitPreview;
        Control? under = null;
        if (_splitButton.IsVisible)
        {
            under = showPreview ? _preview : _editorArea;
        }
        MakeRoomForSplitButton(under);
    }

    /// <summary>
    /// Keeps the bars along the top of the pane the split button floats over, the preview's or the editor's, clear of
    /// it, so that their own buttons are not covered; the bars of the other pane, and all of them in Read, use the
    /// whole width.
    /// </summary>
    private void MakeRoomForSplitButton(Control? under)
    {
        var room = IconButtonLook.Size + AppTheme.Space2;
        foreach (var bar in new[] { _loadingBar, _imagesBar, _accessBar })
        {
            bar.Padding = new Thickness(AppTheme.Space3, AppTheme.Space2, AppTheme.Space3 + (under == _preview ? room : 0), AppTheme.Space2);
        }
        _review.Bar.Padding = new Thickness(0, 0, under == _editorArea ? room : 0, 0);
    }

    /// <summary>The space the preview's bars leave on their right; for tests.</summary>
    internal double PreviewBarsRightPadding => _imagesBar.Padding.Right;

    /// <summary>Draws the document in the font, size and reading width the user chose, in the editor and the preview alike.</summary>
    private void ApplyDocumentFont()
    {
        var settings = _appSession.Settings;
        var family = AppFonts.Document(settings.EditorFont, Loc.Culture);
        _viewer.CjkFontFamily = AppFonts.Cjk(Loc.Culture);
        _editor.CodeFontFamily = family;
        // Code keeps a monospaced font when the prose is in a proportional one.
        _editor.MonospaceFontFamily = AppFonts.Code;
        Avalonia.Controls.Documents.TextElement.SetFontSize(_editor, settings.EditorFontSize);
        Avalonia.Controls.Documents.TextElement.SetFontFamily(_viewer, family);
        Avalonia.Controls.Documents.TextElement.SetFontSize(_viewer, settings.EditorFontSize);
        // The reading column is counted in the font size, so a larger font keeps about as many characters to a line; the
        // editor, the preview beside it and the reader keep their text in a column of the same width.
        var textWidth = PreviewColumn.TextMaxWidth(settings.ReadingWidth, settings.EditorFontSize);
        _editor.TextMaxWidth = textWidth;
        _viewerColumn.MaxWidth = PreviewColumn.MaxWidth(settings.ReadingWidth, settings.EditorFontSize);
        _reader.TextMaxWidth = textWidth;
    }

    /// <summary>Called when the settings change, from this window or another.</summary>
    internal void OnSettingsChanged()
    {
        ApplyDocumentFont();
        if ((_viewer.Options?.ShowFrontMatter ?? false) != _appSession.Settings.ShowFrontMatter)
        {
            _viewer.Options = CreateViewerOptions();
        }
        _aiText.Show();
        if (_appSession.Settings.AutoSave)
        {
            ScheduleAutoSave();
        }
        else
        {
            _autoSave.Cancel();
            _driveUploadTimer.Cancel();
            // A Drive file's draft is kept whatever the setting; only its upload waits for Save.
            KeepDriveDraft();
        }
    }

    /// <summary>Tells the window that what it shows of the document, its name, unsaved changes or status, may have changed.</summary>
    private void ShowState()
    {
        UpdateRestoredBar();
        _window.ShowDocumentState(this);
    }

    public void Dispose()
    {
        _unsubscribeRecent?.Invoke();
        _unsubscribeRecent = null;
        _fileWatcher?.Dispose();
        _fileWatcher = null;
        _autoSave.Dispose();
        _driveUploadTimer.Dispose();
    }
}
