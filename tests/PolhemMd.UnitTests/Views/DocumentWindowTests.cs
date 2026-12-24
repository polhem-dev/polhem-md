using Avalonia.VisualTree;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class DocumentWindowTests : IDisposable
{
    /// <summary>Set to a folder to save what the window looks like there, for a person to check the layout.</summary>
    private const string CaptureVariable = "POLHEM_MD_CAPTURE_DIR";

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "A window opens a file into the editor and the preview")]
    public async Task OpensFile()
    {
        var path = _temp.File(Path.Combine("notes", "hello.md"), "# Hello\n\nSome **bold** text.\n");
        var appSession = NewAppSession();

        var window = appSession.NewWindow();
        await window.Workbench.ActiveDocument.LoadFileAsync(path);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(Path.GetFullPath(path), window.Workbench.ActiveDocument.DocumentPath);
        Assert.Equal("# Hello\n\nSome **bold** text.\n", window.Workbench.ActiveDocument.Document.Text);
        Assert.False(window.Workbench.ActiveDocument.IsBlank);
        Assert.Same(window, appSession.FindWindow(Path.GetFullPath(path)));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A file already open in a window is brought forward instead of opened twice")]
    public async Task DoesNotOpenTwice()
    {
        var path = _temp.File("a.md", "a");
        var appSession = NewAppSession();

        await appSession.OpenFileAsync(path, null);
        await appSession.OpenFileAsync(path, null);

        Assert.Single(appSession.Windows, w => w.Workbench.ActiveDocument.DocumentPath == Path.GetFullPath(path));
        foreach (var window in appSession.Windows.ToList())
        {
            window.Close();
        }
    }

    [AvaloniaFact(DisplayName = "The window is captured in light and dark when a capture folder is given")]
    public async Task Capture()
    {
        var folder = Environment.GetEnvironmentVariable(CaptureVariable);
        Assert.SkipWhen(string.IsNullOrEmpty(folder), $"Set {CaptureVariable} to a folder to capture the window.");

        var notes = Path.Combine(_temp.Path, "notes");
        var path = _temp.File(Path.Combine("notes", "hello.md"),
            "# Polhem MD\n\nA **Markdown** editor with a live preview.\n\n- Lists\n- `code`\n\n```csharp\nvar x = 1;\n```\n\n中文段落，**粗體中文**。\n\n> A quote.\n");
        var setup = _temp.File(Path.Combine("notes", "guides", "setup.md"), "# Setup\n");
        var appSession = NewAppSession();

        foreach (var (variant, name) in new[] { (ThemeVariant.Light, "light"), (ThemeVariant.Dark, "dark") })
        {
            Avalonia.Application.Current!.RequestedThemeVariant = variant;
            var window = appSession.NewWindow();
            await window.Workbench.OpenFolderWorkspaceAsync(notes);
            await window.Workbench.ActiveDocument.LoadFileAsync(path);
            await appSession.OpenFileAsync(setup, window.Workbench);
            window.Workbench.ShowTab(window.Workbench.Tabs[0]);
            for (var i = 0; i < 5; i++)
            {
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            }
            using (var frame = window.CaptureRenderedFrame())
            {
                frame?.Save(Path.Combine(folder!, $"window-{name}.png"), PngBitmapEncoderOptions.Default);
            }
            window.Close();
        }
    }

    [AvaloniaFact(DisplayName = "Unsaved changes show as a dot by the name only when auto save will not write them")]
    public async Task EditedDot()
    {
        var path = _temp.File("a.md", "a");
        var appSession = NewAppSession();
        appSession.Settings.AutoSave = false;
        var window = appSession.NewWindow();
        await window.Workbench.ActiveDocument.LoadFileAsync(path);
        Assert.False(window.Workbench.ShowsEdited);
        Assert.Null(window.Workbench.StatusText);

        window.Workbench.ActiveDocument.Editor.Replace(1, 0, "b");
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.Workbench.ShowsEdited);

        appSession.Settings.AutoSave = true;
        window.Workbench.OnSettingsChanged();
        Assert.False(window.Workbench.ShowsEdited);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The toolbar's toggles are icons named for screen readers, and show the view mode, sidebar and chat")]
    public void ToolbarToggles()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.Workbench.SetMode(DocumentMode.Read);

        var toggles = window.Workbench.ToolbarToggles.ToList();
        Assert.All(toggles, t => Assert.False(string.IsNullOrWhiteSpace(Avalonia.Automation.AutomationProperties.GetName(t))));
        Assert.Contains(toggles, t => Avalonia.Automation.AutomationProperties.GetName(t) == "Read" && t.IsChecked == true);
        Assert.Contains(toggles, t => Avalonia.Automation.AutomationProperties.GetName(t) == "Edit" && t.IsChecked == false);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The settings button at the bottom of the activity bar opens the settings, on every system")]
    public void ActivityBarOpensSettings()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        var name = PolhemMd.Localization.Loc.T(nameof(PolhemMd.Localization.Strings.Action_Settings));

        Dialogs.Click(Dialogs.All<Avalonia.Controls.Button>(window.Workbench.ActivityBar).Single(b => Avalonia.Automation.AutomationProperties.GetName(b) == name));

        var settings = Assert.Single(window.OwnedWindows.OfType<SettingsWindow>());
        settings.Close();
        window.Close();
    }

    [AvaloniaFact(DisplayName = "An unpinned sidebar stays hidden with the pointer at the window's left edge, floats with it on the toggle, and is pinned by the toggle")]
    public void FloatingSidebar()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        if (window.Workbench.ShowsSidebar)
        {
            window.Workbench.ToggleSidebar();
        }
        Dispatcher.UIThread.RunJobs();
        foreach (var x in new[] { 1, ActivityBar.BarWidth + 2, 900 })
        {
            window.MouseMove(new Avalonia.Point(x, 300));
            Dispatcher.UIThread.RunJobs();
            Assert.False(window.Workbench.SidebarFloats);
        }

        window.MouseMove(OnSidebarToggle(window));
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.Workbench.SidebarFloats);
        Assert.False(window.Workbench.ShowsSidebar);

        window.Workbench.ToggleSidebar();
        Assert.True(window.Workbench.ShowsSidebar);
        Assert.False(window.Workbench.SidebarFloats);
        Assert.True(appSession.Settings.ShowSidebar);

        window.Workbench.ToggleSidebar();
        Assert.False(window.Workbench.ShowsSidebar);
        Assert.False(window.Workbench.SidebarFloats);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A floating sidebar hides a moment after the pointer moves away, or on Escape")]
    public async Task FloatingSidebarHides()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.Show();
        if (window.Workbench.ShowsSidebar)
        {
            window.Workbench.ToggleSidebar();
        }
        Dispatcher.UIThread.RunJobs();

        window.MouseMove(OnSidebarToggle(window));
        window.MouseMove(new Avalonia.Point(ActivityBar.BarWidth + 40, 300));
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.Workbench.SidebarFloats);

        window.MouseMove(new Avalonia.Point(900, 400));
        for (var i = 0; i < 100 && window.Workbench.SidebarFloats; i++)
        {
            await Task.Delay(20);
            Dispatcher.UIThread.RunJobs();
        }
        Assert.False(window.Workbench.SidebarFloats);

        window.MouseMove(OnSidebarToggle(window));
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.Workbench.SidebarFloats);
        window.MouseMove(new Avalonia.Point(ActivityBar.BarWidth + 40, 300));
        window.KeyPressQwerty(Avalonia.Input.PhysicalKey.Escape, Avalonia.Input.RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        Assert.False(window.Workbench.SidebarFloats);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Pointing at the sidebar toggle floats an unpinned sidebar, but not right after the toggle unpinned it")]
    public void SidebarToggleHover()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        if (!window.Workbench.ShowsSidebar)
        {
            window.Workbench.ToggleSidebar();
        }
        Dispatcher.UIThread.RunJobs();
        var onToggle = OnSidebarToggle(window);

        window.MouseMove(onToggle);
        Dispatcher.UIThread.RunJobs();
        window.Workbench.ToggleSidebar();
        Dispatcher.UIThread.RunJobs();
        Assert.False(window.Workbench.ShowsSidebar);
        Assert.False(window.Workbench.SidebarFloats);

        window.MouseMove(new Avalonia.Point(900, 400));
        window.MouseMove(onToggle);
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.Workbench.SidebarFloats);
        window.Close();
    }

    private static Avalonia.Point OnSidebarToggle(DocumentWindow window)
    {
        var toggle = window.Workbench.ToolbarToggles.Single(t => Avalonia.Automation.AutomationProperties.GetName(t) == "Pin Sidebar");
        return Avalonia.VisualExtensions.TranslatePoint(toggle, new Avalonia.Point(toggle.Bounds.Width / 2, toggle.Bounds.Height / 2), window)!.Value;
    }

    [AvaloniaFact(DisplayName = "On macOS the Edit menu ends with Emoji & Symbols on Ctrl+Cmd+Space; elsewhere it has no such item")]
    public void EmojiMenuItem()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        var edit = Avalonia.Controls.NativeMenu.GetMenu(window)!.Items.OfType<Avalonia.Controls.NativeMenuItem>()
            .Single(i => (i.Header as string) == "Edit").Menu!;

        var emoji = edit.Items.OfType<Avalonia.Controls.NativeMenuItem>().SingleOrDefault(i => (i.Header as string) == "Emoji & Symbols");

        if (OperatingSystem.IsMacOS())
        {
            Assert.Same(edit.Items[^1], emoji);
            Assert.Equal(new Avalonia.Input.KeyGesture(Avalonia.Input.Key.Space, Avalonia.Input.KeyModifiers.Control | Avalonia.Input.KeyModifiers.Meta), emoji!.Gesture);
        }
        else
        {
            Assert.Null(emoji);
        }
        window.Close();
    }

    [AvaloniaFact(DisplayName = "On macOS the application object answers the action the Emoji & Symbols item sends")]
    public void CharacterPaletteAction()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "The character palette is macOS's.");

        if (OperatingSystem.IsMacOS())
        {
            Assert.True(MacCharacterPalette.CanShow());
        }
    }

    [AvaloniaFact(DisplayName = "Text the window gets while an element has the focus is not given to another")]
    public void TextWithFocus()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.Show();
        window.Workbench.SetMode(DocumentMode.Edit);
        var editor = window.Workbench.ActiveDocument.Editor;
        editor.Markdown = "ab";
        window.Workbench.ActiveDocument.FocusEditor();
        Dispatcher.UIThread.RunJobs();

        var text = new Avalonia.Input.TextInputEventArgs { RoutedEvent = Avalonia.Input.InputElement.TextInputEvent, Text = "x" };
        window.RaiseEvent(text);

        Assert.NotNull(window.FocusManager!.GetFocusedElement());
        Assert.False(text.Handled);
        Assert.Equal("ab", editor.Markdown);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Text that arrives while nothing has the focus, as the macOS emoji picker sends it, goes to the editor that last had it")]
    public void TextWithoutFocus()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.Show();
        window.Workbench.SetMode(DocumentMode.Edit);
        var editor = window.Workbench.ActiveDocument.Editor;
        editor.Markdown = "ab";
        window.Workbench.ActiveDocument.FocusEditor();
        Dispatcher.UIThread.RunJobs();
        editor.CaretOffset = 2;

        // Another window in front leaves this one with no focused element, as the picker does.
        var other = new Avalonia.Controls.Window();
        other.Show();
        other.Activate();
        Dispatcher.UIThread.RunJobs();
        Assert.Null(window.FocusManager!.GetFocusedElement());
        window.RaiseEvent(new Avalonia.Input.TextInputEventArgs { RoutedEvent = Avalonia.Input.InputElement.TextInputEvent, Text = "\U0001F600" });

        Assert.Equal("ab\U0001F600", editor.Markdown);
        other.Close();
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The View and AI menus check Read or Edit, the preview beside the editor, and whether the sidebar is pinned and the formatting bar and the chat are shown")]
    public void MenuChecks()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        var menu = Avalonia.Controls.NativeMenu.GetMenu(window)!;
        // The Edit menu and the Edit choice share a name; only the choice can be checked.
        Avalonia.Controls.NativeMenuItem Find(string header) =>
            Items(menu).Single(i => (i.Header as string) == header && i.ToggleType != Avalonia.Controls.MenuItemToggleType.None);

        Assert.Equal(Avalonia.Controls.MenuItemToggleType.Radio, Find("Read").ToggleType);
        Assert.True(Find("Edit").IsChecked);
        Assert.False(Find("Read").IsChecked);
        Assert.True(Find("Preview Beside Editor").IsChecked);
        Assert.Equal(Avalonia.Controls.MenuItemToggleType.CheckBox, Find("Pin Sidebar").ToggleType);
        Assert.Equal(window.Workbench.ShowsSidebar, Find("Pin Sidebar").IsChecked);
        Assert.True(Find("Show or Hide Formatting Bar").IsChecked);
        Assert.False(Find("Show or Hide AI Chat").IsChecked);

        window.Workbench.SetMode(DocumentMode.Read);
        window.Workbench.ToggleSidebar();
        window.Workbench.ToggleFormattingBar();
        window.Workbench.ToggleChat();

        Assert.False(Find("Edit").IsChecked);
        Assert.True(Find("Read").IsChecked);
        Assert.False(Find("Preview Beside Editor").IsChecked);
        Assert.Equal(window.Workbench.ShowsSidebar, Find("Pin Sidebar").IsChecked);
        Assert.False(Find("Show or Hide Formatting Bar").IsChecked);
        Assert.True(Find("Show or Hide AI Chat").IsChecked);
        window.Close();

        static IEnumerable<Avalonia.Controls.NativeMenuItem> Items(Avalonia.Controls.NativeMenu menu) =>
            menu.Items.OfType<Avalonia.Controls.NativeMenuItem>().SelectMany(i => i.Menu is { } sub ? Items(sub).Prepend(i) : [i]);
    }

    [AvaloniaFact(DisplayName = "The Help menu offers to report an issue, at the project's issues on GitHub")]
    public void ReportIssue()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        var menu = Avalonia.Controls.NativeMenu.GetMenu(window)!;
        var help = menu.Items.OfType<Avalonia.Controls.NativeMenuItem>().Single(i => (i.Header as string) == "Help");

        Assert.Contains(help.Menu!.Items.OfType<Avalonia.Controls.NativeMenuItem>(), i => (i.Header as string) == "Report an Issue");
        Assert.Equal("https://github.com/polhem-dev/polhem-md/issues", ProjectLinks.Issues.AbsoluteUri);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The formatting bar shows at first, and hiding it is remembered for new windows")]
    public void FormattingBar()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        Assert.True(window.Workbench.ActiveDocument.Editor.ShowToolbar);

        window.Workbench.ToggleFormattingBar();
        Assert.False(window.Workbench.ActiveDocument.Editor.ShowToolbar);
        Assert.False(appSession.Settings.ShowFormattingBar);

        var second = appSession.NewWindow();
        Assert.False(second.Workbench.ActiveDocument.Editor.ShowToolbar);
        window.Close();
        second.Close();
    }

    [AvaloniaFact(DisplayName = "The document's font and size follow the settings, in the editor and the preview")]
    public void DocumentFont()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        Assert.Equal("Inter", window.Workbench.ActiveDocument.Editor.CodeFontFamily.FamilyNames[0]);

        appSession.Settings.EditorFont = EditorFont.Mono;
        appSession.Settings.EditorFontSize = 18;
        appSession.OnSettingsChanged();

        Assert.Equal("Menlo", window.Workbench.ActiveDocument.Editor.CodeFontFamily.FamilyNames[0]);
        Assert.Equal(18, Avalonia.Controls.Documents.TextElement.GetFontSize(window.Workbench.ActiveDocument.Editor));
        window.Close();
    }

    [AvaloniaTheory(DisplayName = "The reading column widens with the document's font size, the editor, the preview and the reader keeping the same text width, and the reader the preview's padding")]
    [InlineData("Standard", 750, 1000)]
    [InlineData("Wide", 945, 1260)]
    public void ReadingColumnFollowsFontSize(string readingWidth, double at15, double at20)
    {
        var width = Enum.Parse<ReadingWidth>(readingWidth);
        var appSession = NewAppSession();
        appSession.Settings.ReadingWidth = width;
        var window = appSession.NewWindow();
        var document = window.Workbench.ActiveDocument;
        Assert.Equal(at15, document.Editor.TextMaxWidth);

        appSession.Settings.EditorFontSize = 20;
        appSession.OnSettingsChanged();

        Assert.Equal(at20, document.Editor.TextMaxWidth);
        Assert.Equal(PolhemMd.Theme.PreviewColumn.TextMaxWidth(width, 20), document.Editor.TextMaxWidth);
        Assert.Equal(document.Editor.TextMaxWidth, document.Reader.TextMaxWidth);
        Assert.Equal(PolhemMd.Theme.PreviewColumn.TextPadding, document.Reader.TextPadding);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A file made with New File opens with the caret in the editor, shown beside the preview even when only the preview was")]
    public async Task NewFileFocusesEditor()
    {
        _temp.File("a.md", "a");
        var appSession = NewAppSession(firstRun: true);
        var window = appSession.NewWindow();
        window.Show();
        window.Workbench.ShowFolder(_temp.Path);

        window.Workbench.Sidebar.StartNewFile("ideas");
        window.Workbench.Sidebar.ConfirmNewFile();
        for (var i = 0; i < 5 && window.Workbench.ActiveDocument.DocumentPath is null; i++)
        {
            await Task.Delay(20);
            Dispatcher.UIThread.RunJobs();
        }
        Dispatcher.UIThread.RunJobs();

        Assert.EndsWith("ideas.md", window.Workbench.ActiveDocument.DocumentPath, StringComparison.Ordinal);
        Assert.Equal(DocumentMode.Edit, window.Workbench.Mode);
        Assert.True(window.Workbench.ActiveDocument.Editor.IsKeyboardFocusWithin);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The Edit menu's Undo and Redo work on the document when the editor has the caret")]
    public async Task EditMenuUndoRedo()
    {
        var path = _temp.File("a.md", "one");
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await window.Workbench.ActiveDocument.LoadFileAsync(path);
        window.Workbench.ActiveDocument.Editor.Replace(3, 0, " two");

        window.Workbench.Undo();
        Assert.Equal("one", window.Workbench.ActiveDocument.Editor.Markdown);
        window.Workbench.Redo();
        Assert.Equal("one two", window.Workbench.ActiveDocument.Editor.Markdown);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The Edit menu's clipboard and selection commands go to the editor when it has the focus")]
    public async Task EditMenuClipboard()
    {
        var path = _temp.File("a.md", "one two");
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await window.Workbench.ActiveDocument.LoadFileAsync(path);
        window.Workbench.ActiveDocument.Editor.Focus();
        Dispatcher.UIThread.RunJobs();
        Assert.IsType<Polhem.Markdown.Avalonia.MarkdownEditor>(window.Workbench.FocusTarget());

        window.Workbench.ActiveDocument.Editor.Select(1, 0);
        window.Workbench.ExpandSelection();
        Assert.Equal("one", window.Workbench.ActiveDocument.Editor.SelectedText);
        window.Workbench.ShrinkSelection();
        Assert.Equal(string.Empty, window.Workbench.ActiveDocument.Editor.SelectedText);

        window.Workbench.SelectAll();
        Assert.Equal("one two", window.Workbench.ActiveDocument.Editor.SelectedText);
        window.Workbench.Cut();
        Assert.Equal(string.Empty, window.Workbench.ActiveDocument.Editor.Markdown);
        window.Workbench.Undo();
        Assert.Equal("one two", window.Workbench.ActiveDocument.Editor.Markdown);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The editor's context menu cuts, copies, pastes, selects all, and expands and shrinks the selection")]
    public async Task EditorContextMenuClipboard()
    {
        var path = _temp.File("a.md", "one two");
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.Show();
        await window.Workbench.ActiveDocument.LoadFileAsync(path);
        window.Workbench.SetMode(DocumentMode.Edit);
        var editor = window.Workbench.ActiveDocument.Editor;
        var items = editor.ContextMenu!.Items.OfType<Avalonia.Controls.MenuItem>().ToList();
        Assert.Equal(
            new[]
            {
                Strings.MenuItem_EditWithAi, Strings.MenuItem_Cut, Strings.MenuItem_Copy, Strings.MenuItem_Paste,
                Strings.MenuItem_SelectAll, Strings.MenuItem_ExpandSelection, Strings.MenuItem_ShrinkSelection,
            }.Select(k => Loc.T(k)),
            items.Select(i => i.Header));
        void Click(string name) =>
            items.Single(i => Equals(i.Header, Loc.T(name))).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.MenuItem.ClickEvent));
        async Task<string?> ClipboardText()
        {
            Dispatcher.UIThread.RunJobs();
            return await Avalonia.Input.Platform.ClipboardExtensions.TryGetTextAsync(window.Clipboard!);
        }

        editor.Select(0, 3);
        Click(nameof(Strings.MenuItem_Copy));
        Assert.Equal("one", await ClipboardText());
        Assert.Equal("one two", editor.Markdown);

        editor.Select(4, 3);
        Click(nameof(Strings.MenuItem_Cut));
        Assert.Equal("two", await ClipboardText());
        Assert.Equal("one ", editor.Markdown);

        editor.Select(0, 3);
        Click(nameof(Strings.MenuItem_Paste));
        for (var i = 0; i < 100 && editor.Markdown != "two "; i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
        Assert.Equal("two ", editor.Markdown);

        Click(nameof(Strings.MenuItem_SelectAll));
        Assert.Equal("two ", editor.SelectedText);

        editor.Select(1, 0);
        Click(nameof(Strings.MenuItem_ExpandSelection));
        Assert.Equal("two", editor.SelectedText);
        Click(nameof(Strings.MenuItem_ShrinkSelection));
        Assert.Equal((1, 0), (editor.SelectionStart, editor.SelectionLength));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The Edit menu's clipboard commands go to a text box that has the focus, not to the document")]
    public async Task EditMenuClipboardTextBox()
    {
        var path = _temp.File("a.md", "# Notes\n\nA paragraph.\n");
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.Show();
        await window.Workbench.ActiveDocument.LoadFileAsync(path);
        window.Workbench.SetMode(DocumentMode.Edit);
        window.Workbench.ActiveDocument.Editor.CaretOffset = 12;
        Assert.True(window.Workbench.ActiveDocument.Inline.Open());
        var box = window.Workbench.ActiveDocument.Inline.Input;
        box.Text = "Shorten it";
        box.Focus();
        Dispatcher.UIThread.RunJobs();
        Assert.Same(box, window.Workbench.FocusTarget());

        window.Workbench.SelectAll();
        Assert.Equal("Shorten it", box.SelectedText);
        await Avalonia.Input.Platform.ClipboardExtensions.SetTextAsync(window.Clipboard!, string.Empty);
        await window.Workbench.CopyAsync();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Shorten it", await Avalonia.Input.Platform.ClipboardExtensions.TryGetTextAsync(window.Clipboard!));
        Assert.Equal("Shorten it", box.Text);
        window.Workbench.Cut();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(string.Empty, box.Text);
        await window.Workbench.PasteAsync();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("Shorten it", box.Text);
        Assert.Equal("# Notes\n\nA paragraph.\n", window.Workbench.ActiveDocument.Editor.Markdown);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The Edit menu's clipboard commands do nothing when the focus is on a control that does not take them")]
    public async Task EditMenuClipboardNothingFocused()
    {
        var path = _temp.File("a.md", "one two");
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.Show();
        await window.Workbench.ActiveDocument.LoadFileAsync(path);
        await Avalonia.Input.Platform.ClipboardExtensions.SetTextAsync(window.Clipboard!, "pasted");
        var button = window.GetVisualDescendants().OfType<Avalonia.Controls.Button>().First(b => b.IsEffectivelyVisible && b.Focusable);
        button.Focus();
        Dispatcher.UIThread.RunJobs();
        Assert.Same(button, window.FocusManager!.GetFocusedElement());
        Assert.Null(window.Workbench.FocusTarget());

        window.Workbench.SelectAll();
        window.Workbench.Cut();
        await window.Workbench.CopyAsync();
        await window.Workbench.PasteAsync();

        Assert.Equal("one two", window.Workbench.ActiveDocument.Editor.Markdown);
        Assert.Equal("pasted", await Avalonia.Input.Platform.ClipboardExtensions.TryGetTextAsync(window.Clipboard!));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Select All and Copy from the Edit menu work in the preview, through its own commands")]
    public async Task EditMenuCopiesPreview()
    {
        var path = _temp.File("a.md", "Hello preview\n");
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.Show();
        await window.Workbench.ActiveDocument.LoadFileAsync(path);
        window.Workbench.SetMode(DocumentMode.Read);
        Dispatcher.UIThread.RunJobs();
        var text = window.Workbench.ActiveDocument.Reader.Viewer!.GetVisualDescendants().OfType<Avalonia.Controls.SelectableTextBlock>().First();
        text.Focusable = true;
        text.Focus();
        Dispatcher.UIThread.RunJobs();
        Assert.IsType<Polhem.Markdown.Avalonia.MarkdownViewer>(window.Workbench.FocusTarget());

        window.Workbench.SelectAll();
        await window.Workbench.CopyAsync();
        Dispatcher.UIThread.RunJobs();

        var copied = await Avalonia.Input.Platform.ClipboardExtensions.TryGetTextAsync(window.Clipboard!);
        Assert.Contains("Hello preview", copied, StringComparison.Ordinal);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The editor writes prose with line spacing in a reading column, and code in a monospaced font")]
    public void EditorProseLayout()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();

        Assert.True(window.Workbench.ActiveDocument.Editor.LineSpacing > 1);
        Assert.True(double.IsFinite(window.Workbench.ActiveDocument.Editor.TextMaxWidth));
        Assert.Equal(PolhemMd.Theme.AppFonts.Code, window.Workbench.ActiveDocument.Editor.MonospaceFontFamily);
        window.Close();
    }

    /// <summary>
    /// An app session whose windows show the editor beside the preview, as the tests of the editor need; or, with
    /// <paramref name="firstRun"/>, one with the settings of a first run.
    /// </summary>
    private AppSession NewAppSession(bool firstRun = false)
    {
        var appSession = new AppSession(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        if (!firstRun)
        {
            appSession.Settings.Mode = DocumentMode.Edit;
        }
        return appSession;
    }
}
