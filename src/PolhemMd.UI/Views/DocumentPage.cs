using Avalonia.Controls;
using Avalonia.Controls.Platform;
using Avalonia.Input;
using Avalonia.Layout;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The single-view UI's page for one document, with its name at the top: a <see cref="DocumentView"/> that reads it in
/// the reader, with the table of contents on the rail along its edge, or edits it. Editing shows the editor alone on a
/// narrow screen and the preview beside it on a wide one, with the formatting toolbar above it. The AI chat is about the
/// same document.
/// </summary>
internal sealed partial class DocumentPage : ContentPage
{
    private readonly MainView _main;
    private readonly AppSessionBase _appSession;
    private readonly TextBlock _title;
    private readonly TextBlock _status;
    private bool _savesByDownload;
    private DocumentMode _mode = DocumentMode.Read;
    private bool _mayLeave;
    private TopLevel? _topLevel;
    private bool _lastPressByTouch;
    private bool _keyboardOpen;

    public DocumentPage(MainView main, AppSessionBase appSession, string name)
    {
        _main = main;
        _appSession = appSession;
        _title = MainView.PageTitle(name);
        _status = AppTheme.Secondary(new TextBlock { FontSize = 11, IsVisible = false, TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis });
        Header = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { _title, _status } };

        View = new DocumentView(appSession, main);
        // A touch screen has no shortcuts to format with, so the toolbar is always there, whatever the desktop setting.
        View.Editor.ShowToolbar = true;
        // A long press on a touch screen opens the context menu, where there is no other way to the clipboard.
        View.Editor.ContextMenu = EditorMenu();

        SaveButton = new IconButton(AppIcons.Save, nameof(Strings.Action_Save), Shortcuts.Save);
        SaveButton.Click += (_, _) => _ = SaveAsync();
        SplitButton = new IconToggleButton(AppIcons.Columns2, nameof(Strings.View_SplitPreview), Shortcuts.SplitPreview);
        SplitButton.Click += (_, _) => View.ToggleSplitPreview();
        EditButton = new IconButton(AppIcons.PencilLine, nameof(Strings.Mode_Edit), Shortcuts.ToggleMode);
        EditButton.Click += (_, _) => SetMode(DocumentMode.Edit);
        ReadButton = new IconButton(AppIcons.BookOpen, nameof(Strings.Mode_Read), Shortcuts.ToggleMode);
        ReadButton.Click += (_, _) => SetMode(DocumentMode.Read);
        ChatButton = CreateChatButton();
        ExportButton = Views.ExportButton.Create(() => View);
        MainView.SetCommandBar(this, new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = AppTheme.Space1,
            Children = { SaveButton, ExportButton, SplitButton, ChatButton, EditButton, ReadButton },
        });
        KeyBindings.Add(new KeyBinding { Gesture = Shortcuts.ToggleMode, Command = new RelayCommand(ToggleMode) });
        KeyBindings.Add(new KeyBinding { Gesture = Shortcuts.Save, Command = new RelayCommand(() => _ = SaveAsync()) });

        // The on-screen keyboard takes the bottom of the screen; the page gives up that room so the text stays above it.
        (_sheet, _column, SheetHandle) = CreateChatPlaces();
        Content = new InputPaneAwareDecorator { Behavior = InputPaneAwareBehavior.Resize, Child = _layout };
        NotePointer(this);
        Navigating += AskBeforeLeavingAsync;
        SetMode(DocumentMode.Read);
        Loc.Follow(this, ShowState);
    }

    /// <summary>Whether a GitHub file is on its repository's default branch, which the recent list then leaves out.</summary>
    internal bool OnDefaultBranch { get; init; }

    /// <summary>What reads and edits the document.</summary>
    internal DocumentView View { get; }

    /// <summary>Whether the page reads its document or edits it.</summary>
    internal DocumentMode Mode => _mode;

    /// <summary>Saves what auto save does not: shown while editing with auto save off, or a document with no file yet.</summary>
    internal IconButton SaveButton { get; }

    /// <summary>Exports the document as an HTML page or a PDF.</summary>
    internal IconButton ExportButton { get; }

    /// <summary>Puts the preview beside the editor or takes it away; shown while editing on a wide screen.</summary>
    internal IconToggleButton SplitButton { get; }

    internal IconButton EditButton { get; }

    internal IconButton ReadButton { get; }

    /// <summary>The name in the top bar.</summary>
    internal string? Title => _title.Text;

    /// <summary>The save state under the name while editing; for tests.</summary>
    internal string? StatusText => _status.IsVisible ? _status.Text : null;

    protected override Type StyleKeyOverride => typeof(ContentPage);

    /// <summary>Reads or edits the document, and shows the buttons that go with it.</summary>
    internal void SetMode(DocumentMode mode)
    {
        if (mode == DocumentMode.Edit && !CanEdit)
        {
            mode = DocumentMode.Read;
        }
        var editing = mode == DocumentMode.Edit && _mode != DocumentMode.Edit;
        _mode = mode;
        View.ApplyMode(mode);
        ApplyChat();
        _chat?.ShowHints();
        ShowState();
        if (editing)
        {
            View.FocusEditor();
        }
    }

    /// <summary>Shows the document's name, once it is read, in the top bar.</summary>
    internal void ShowName()
    {
        if (!View.IsBlank)
        {
            _title.Text = View.Document.DisplayName;
        }
    }

    /// <summary>Shows the document's name, and while editing whether its changes are saved, with the buttons that apply.</summary>
    internal void ShowState()
    {
        ShowName();
        var editing = _mode == DocumentMode.Edit;
        _status.Text = editing ? SaveState() : null;
        _status.IsVisible = !string.IsNullOrEmpty(_status.Text);
        EditButton.IsVisible = !editing && CanEdit;
        ReadButton.IsVisible = editing;
        SplitButton.IsVisible = editing && _main.IsWide;
        SplitButton.IsChecked = View.SplitPreview;
        SaveButton.IsVisible = editing && NeedsSaveButton;
        if (View.SavesByDownload != _savesByDownload)
        {
            // Where saving downloads a new file, the button says so.
            _savesByDownload = View.SavesByDownload;
            IconButtonLook.Apply(SaveButton, AppIcons.Save, _savesByDownload ? nameof(Strings.Action_Download) : nameof(Strings.Action_Save), Shortcuts.Save);
        }
    }

    private bool CanEdit => !View.IsBlank && !View.Document.IsReadOnly;

    /// <summary>
    /// Whether saving is the user's to do: auto save is off, or the document has no file yet, or one that cannot be
    /// written in place. A GitHub file's changes are kept as a draft and go to GitHub from the desktop window.
    /// </summary>
    private bool NeedsSaveButton
    {
        get
        {
            var document = View.Document;
            if (document.GitHub is not null)
            {
                return false;
            }
            return !_appSession.Settings.AutoSave || (document.Path is null && document.Drive is null && document.Stored is not { CanWrite: true });
        }
    }

    /// <summary>What the line under the name says about the changes.</summary>
    private string? SaveState()
    {
        if (View.IsBlank)
        {
            return null;
        }
        if (View.Error is { } error)
        {
            return error;
        }
        var document = View.Document;
        var uploading = document.Drive is not null && _appSession.Settings.AutoSave;
        if (document.IsDirty)
        {
            // Changes auto save writes, or uploads, in a moment are on their way rather than unsaved.
            return View.CanAutoSave || uploading ? Loc.T(nameof(Strings.Document_Saving)) : Loc.T(nameof(Strings.Document_Edited));
        }
        if (View.SavesByDownload)
        {
            return Loc.T(nameof(Strings.Status_SavesByDownload));
        }
        return document.Path is not null || document.Drive is not null || document.Stored is not null ? Loc.T(nameof(Strings.Document_Saved)) : null;
    }

    private void ToggleMode() => SetMode(_mode == DocumentMode.Read ? DocumentMode.Edit : DocumentMode.Read);

    private async Task SaveAsync()
    {
        if (_mode == DocumentMode.Edit && !View.IsBlank)
        {
            await View.SaveAsync();
            ShowState();
        }
    }

    private ContextMenu EditorMenu()
    {
        static MenuItem Item(string name, Action click)
        {
            var item = LocBindings.Bind(new MenuItem(), Avalonia.Controls.Primitives.HeaderedSelectingItemsControl.HeaderProperty, name);
            item.Click += (_, _) => click();
            return item;
        }
        return new ContextMenu
        {
            Items =
            {
                Item(nameof(Strings.MenuItem_EditWithAi), () => View.EditWithAi(touch: _lastPressByTouch)),
                new Separator(),
                Item(nameof(Strings.MenuItem_Cut), View.Editor.Cut),
                Item(nameof(Strings.MenuItem_Copy), View.Editor.Copy),
                Item(nameof(Strings.MenuItem_Paste), () => _ = View.Editor.PasteAsync()),
                new Separator(),
                Item(nameof(Strings.MenuItem_SelectAll), View.Editor.SelectAll),
                Item(nameof(Strings.MenuItem_ExpandSelection), View.Editor.ExpandSelection),
                Item(nameof(Strings.MenuItem_ShrinkSelection), View.Editor.ShrinkSelection),
            },
        };
    }

    /// <summary>
    /// Asks what to do with changes auto save does not write before the page goes back, and stays when the user cancels.
    /// </summary>
    private async Task AskBeforeLeavingAsync(NavigatingFromEventArgs args)
    {
        if (_mayLeave || args.NavigationType == NavigationType.Push || View.IsBlank)
        {
            return;
        }
        View.FlushAutoSave();
        if (View.HasChangesToAskAbout() && !await View.ConfirmCloseAsync())
        {
            args.Cancel = true;
            return;
        }
        _mayLeave = true;
    }

    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _topLevel = TopLevel.GetTopLevel(this);
        if (_topLevel?.InputPane is { } pane)
        {
            pane.StateChanged += OnInputPaneChanged;
        }
    }

    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_topLevel?.InputPane is { } pane)
        {
            pane.StateChanged -= OnInputPaneChanged;
        }
        _topLevel = null;
    }

    /// <summary>
    /// Notes whether presses in <paramref name="control"/> are by touch, which some actions follow; the top bar is not
    /// inside the page, so its buttons are noted on their own.
    /// </summary>
    private void NotePointer(Control control) =>
        control.AddHandler(PointerPressedEvent, (_, e) => _lastPressByTouch = e.Pointer.Type == PointerType.Touch, Avalonia.Interactivity.RoutingStrategies.Tunnel, handledEventsToo: true);

    private void OnInputPaneChanged(object? sender, InputPaneStateEventArgs e) => OnKeyboardChanged(e.NewState == InputPaneState.Open);

    /// <summary>
    /// Called when the on-screen keyboard opens or closes: the caret is brought back into view above it, and the chat
    /// panel takes most of the room left, so the conversation still shows above the prompt.
    /// </summary>
    internal void OnKeyboardChanged(bool open)
    {
        _keyboardOpen = open;
        PlaceSheet();
        if (open && _mode == DocumentMode.Edit)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(
                () => View.Editor.ScrollToSourceOffset(View.Editor.CaretOffset),
                Avalonia.Threading.DispatcherPriority.Background);
        }
    }

    /// <summary>Connects the model again on coming back, since the settings may have changed it meanwhile.</summary>
    protected override void OnNavigatedTo(NavigatedToEventArgs args)
    {
        base.OnNavigatedTo(args);
        if (args.NavigationType == NavigationType.Pop && _chat is not null)
        {
            _ = _chat.UpdateModelAsync();
        }
    }

    /// <summary>Called when the document is read, or another took its place: the chat's hints follow it.</summary>
    internal void OnDocumentShown() => _chat?.ShowHints();

    /// <summary>Called before another document takes the place of this one: the conversation goes with it.</summary>
    internal void OnDocumentReplacing(string? path) => _chat?.ShowDocument(View, path);

    /// <summary>Called once the document has a file, or another: the conversation is kept under it.</summary>
    internal void OnDocumentSaved(string path) => _chat?.OnDocumentSaved(View, path);

    /// <summary>Lays the page out again for a screen that became wide, or narrow.</summary>
    internal void OnWidthChanged() => SetMode(_mode);

    /// <summary>Lets the document go once the page is left, rather than covered by another.</summary>
    protected override void OnNavigatedFrom(NavigatedFromEventArgs args)
    {
        base.OnNavigatedFrom(args);
        if (args.NavigationType != NavigationType.Push)
        {
            _chat?.Forget(View);
            View.FlushAutoSave();
            View.OnClosing();
            View.Dispose();
        }
    }
}
