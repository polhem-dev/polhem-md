using Avalonia.VisualTree;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using PolhemMd.Credentials;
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
        var workspace = NewWorkspace();

        var window = workspace.NewWindow();
        await window.ActiveDocument.LoadFileAsync(path);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(Path.GetFullPath(path), window.ActiveDocument.DocumentPath);
        Assert.Equal("# Hello\n\nSome **bold** text.\n", window.ActiveDocument.Document.Text);
        Assert.False(window.ActiveDocument.IsBlank);
        Assert.Same(window, workspace.FindWindow(Path.GetFullPath(path)));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Only the preview shows in a reader with a table of contents, whose pin is remembered, and beside the editor it does not")]
    public void PreviewOutline()
    {
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();
        window.ActiveDocument.Editor.Markdown = "# One\n\ntext\n\n## Two\n\nmore\n";
        window.SetViewMode(ViewMode.Split);
        Assert.False(window.ActiveDocument.PreviewHasOutline);

        window.SetViewMode(ViewMode.PreviewOnly);
        Assert.True(window.ActiveDocument.PreviewHasOutline);
        Assert.True(window.ActiveDocument.Reader.IsVisible);
        Assert.Equal("Contents", window.ActiveDocument.Reader.OutlineLabel);
        window.ActiveDocument.Reader.OutlinePinned = true;
        Assert.True(workspace.Settings.PinOutline);

        window.SetViewMode(ViewMode.Split);
        Assert.False(window.ActiveDocument.PreviewHasOutline);
        Assert.False(window.ActiveDocument.Reader.IsVisible);
        window.Close();

        var second = workspace.NewWindow();
        second.SetViewMode(ViewMode.PreviewOnly);
        Assert.True(second.ActiveDocument.Reader.OutlinePinned);
        second.Close();
    }

    [AvaloniaFact(DisplayName = "Moving the preview into the reader and back keeps the place being read")]
    public async Task PreviewKeepsPlace()
    {
        var path = _temp.File("long.md", string.Concat(Enumerable.Range(1, 120).Select(i => $"## Heading {i}\n\nParagraph {i}.\n\n")));
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();
        window.Show();
        await window.ActiveDocument.LoadFileAsync(path);
        window.SetViewMode(ViewMode.Split);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        var middle = window.ActiveDocument.Editor.Markdown!.IndexOf("## Heading 60", StringComparison.Ordinal);
        window.ActiveDocument.ScrollPreviewTo(middle);
        Dispatcher.UIThread.RunJobs();

        window.SetViewMode(ViewMode.PreviewOnly);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.ActiveDocument.Reader.ScrollViewer!.Offset.Y > 0, "the reader starts at the top");

        window.SetViewMode(ViewMode.Split);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.ActiveDocument.Editor.FirstVisibleSourceOffset > 0, "the editor went back to the top");
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A new, empty document shows the welcome in the preview, until there is text or a file")]
    public async Task Welcome()
    {
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();
        Assert.True(window.ActiveDocument.ShowsWelcome);

        window.ActiveDocument.Editor.Markdown = "# Notes";
        Assert.False(window.ActiveDocument.ShowsWelcome);
        window.ActiveDocument.Editor.Markdown = string.Empty;
        Assert.True(window.ActiveDocument.ShowsWelcome);

        await window.ActiveDocument.LoadFileAsync(_temp.File("empty.md", string.Empty));
        Assert.False(window.ActiveDocument.ShowsWelcome);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The welcome asks to start typing only while the editor shows")]
    public void WelcomeTypingHint()
    {
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();

        window.SetViewMode(ViewMode.Split);
        Assert.True(window.ActiveDocument.WelcomeAsksToType);
        window.SetViewMode(ViewMode.PreviewOnly);
        Assert.False(window.ActiveDocument.WelcomeAsksToType);
        window.SetViewMode(ViewMode.EditorOnly);
        Assert.True(window.ActiveDocument.WelcomeAsksToType);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The view mode switches between the editor, both, and the preview, and is remembered")]
    public void SwitchesViewMode()
    {
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();

        window.SetViewMode(ViewMode.PreviewOnly);
        Assert.Equal(ViewMode.PreviewOnly, window.ViewMode);
        Assert.Equal(ViewMode.PreviewOnly, workspace.Settings.ViewMode);

        window.SetViewMode(ViewMode.EditorOnly);
        Assert.Equal(ViewMode.EditorOnly, workspace.Settings.ViewMode);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A file already open in a window is brought forward instead of opened twice")]
    public async Task DoesNotOpenTwice()
    {
        var path = _temp.File("a.md", "a");
        var workspace = NewWorkspace();

        await workspace.OpenFileAsync(path, null);
        await workspace.OpenFileAsync(path, null);

        Assert.Single(workspace.Windows, w => w.ActiveDocument.DocumentPath == Path.GetFullPath(path));
        foreach (var window in workspace.Windows.ToList())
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
        var workspace = NewWorkspace();
        workspace.Settings.LastFolder = notes;

        foreach (var (variant, name) in new[] { (ThemeVariant.Light, "light"), (ThemeVariant.Dark, "dark") })
        {
            Avalonia.Application.Current!.RequestedThemeVariant = variant;
            var window = workspace.NewWindow();
            await window.ActiveDocument.LoadFileAsync(path);
            await workspace.OpenFileAsync(setup, window);
            window.ShowTab(window.Tabs[0]);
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
        var workspace = NewWorkspace();
        workspace.Settings.AutoSave = false;
        var window = workspace.NewWindow();
        await window.ActiveDocument.LoadFileAsync(path);
        Assert.False(window.ShowsEdited);
        Assert.Null(window.StatusText);

        window.ActiveDocument.Editor.Replace(1, 0, "b");
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.ShowsEdited);

        workspace.Settings.AutoSave = true;
        window.OnSettingsChanged();
        Assert.False(window.ShowsEdited);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The toolbar's toggles are icons named for screen readers, and show the view mode, sidebar and chat")]
    public void ToolbarToggles()
    {
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();
        window.SetViewMode(ViewMode.PreviewOnly);

        var toggles = window.ToolbarToggles.ToList();
        Assert.All(toggles, t => Assert.False(string.IsNullOrWhiteSpace(Avalonia.Automation.AutomationProperties.GetName(t))));
        Assert.Contains(toggles, t => Avalonia.Automation.AutomationProperties.GetName(t) == "Preview Only" && t.IsChecked == true);
        Assert.Contains(toggles, t => Avalonia.Automation.AutomationProperties.GetName(t) == "Editor Only" && t.IsChecked == false);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The settings button at the bottom of the activity bar opens the settings, on every system")]
    public void ActivityBarOpensSettings()
    {
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();
        var name = PolhemMd.Localization.Loc.T(nameof(PolhemMd.Localization.Strings.Action_Settings));

        Dialogs.Click(Dialogs.All<Avalonia.Controls.Button>(window.ActivityBar).Single(b => Avalonia.Automation.AutomationProperties.GetName(b) == name));

        var settings = Assert.Single(window.OwnedWindows.OfType<SettingsWindow>());
        settings.Close();
        window.Close();
    }

    [AvaloniaFact(DisplayName = "An unpinned sidebar floats over the document while the pointer is at the window's left edge, and the toggle pins it")]
    public void FloatingSidebar()
    {
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();
        if (window.ShowsSidebar)
        {
            window.ToggleSidebar();
        }
        Dispatcher.UIThread.RunJobs();
        Assert.False(window.SidebarFloats);

        window.MouseMove(new Avalonia.Point(ActivityBar.BarWidth + 2, 300));
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.SidebarFloats);
        Assert.False(window.ShowsSidebar);

        window.ToggleSidebar();
        Assert.True(window.ShowsSidebar);
        Assert.False(window.SidebarFloats);
        Assert.True(workspace.Settings.ShowSidebar);

        window.ToggleSidebar();
        Assert.False(window.ShowsSidebar);
        Assert.False(window.SidebarFloats);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A floating sidebar hides a moment after the pointer moves away, or on Escape")]
    public async Task FloatingSidebarHides()
    {
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();
        window.Show();
        if (window.ShowsSidebar)
        {
            window.ToggleSidebar();
        }
        Dispatcher.UIThread.RunJobs();

        window.MouseMove(new Avalonia.Point(ActivityBar.BarWidth + 2, 300));
        window.MouseMove(new Avalonia.Point(ActivityBar.BarWidth + 40, 300));
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.SidebarFloats);

        window.MouseMove(new Avalonia.Point(900, 400));
        for (var i = 0; i < 100 && window.SidebarFloats; i++)
        {
            await Task.Delay(20);
            Dispatcher.UIThread.RunJobs();
        }
        Assert.False(window.SidebarFloats);

        window.MouseMove(new Avalonia.Point(ActivityBar.BarWidth + 2, 300));
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.SidebarFloats);
        window.MouseMove(new Avalonia.Point(ActivityBar.BarWidth + 40, 300));
        window.KeyPressQwerty(Avalonia.Input.PhysicalKey.Escape, Avalonia.Input.RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        Assert.False(window.SidebarFloats);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Pointing at the sidebar toggle floats an unpinned sidebar, but not right after the toggle unpinned it")]
    public void SidebarToggleHover()
    {
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();
        if (!window.ShowsSidebar)
        {
            window.ToggleSidebar();
        }
        Dispatcher.UIThread.RunJobs();
        var toggle = window.ToolbarToggles.Single(t => Avalonia.Automation.AutomationProperties.GetName(t) == "Pin Sidebar");
        var onToggle = Avalonia.VisualExtensions.TranslatePoint(toggle, new Avalonia.Point(toggle.Bounds.Width / 2, toggle.Bounds.Height / 2), window)!.Value;

        window.MouseMove(onToggle);
        Dispatcher.UIThread.RunJobs();
        window.ToggleSidebar();
        Dispatcher.UIThread.RunJobs();
        Assert.False(window.ShowsSidebar);
        Assert.False(window.SidebarFloats);

        window.MouseMove(new Avalonia.Point(900, 400));
        window.MouseMove(onToggle);
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.SidebarFloats);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The View and AI menus check the view mode, and whether the sidebar is pinned and the formatting bar and the chat are shown")]
    public void MenuChecks()
    {
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();
        var menu = Avalonia.Controls.NativeMenu.GetMenu(window)!;
        Avalonia.Controls.NativeMenuItem Find(string header) => Items(menu).Single(i => (i.Header as string) == header);

        Assert.Equal(Avalonia.Controls.MenuItemToggleType.Radio, Find("Editor Only").ToggleType);
        Assert.True(Find("Editor and Preview").IsChecked);
        Assert.False(Find("Preview Only").IsChecked);
        Assert.Equal(Avalonia.Controls.MenuItemToggleType.CheckBox, Find("Pin Sidebar").ToggleType);
        Assert.Equal(window.ShowsSidebar, Find("Pin Sidebar").IsChecked);
        Assert.False(Find("Show or Hide Formatting Bar").IsChecked);
        Assert.False(Find("Show or Hide AI Chat").IsChecked);

        window.SetViewMode(ViewMode.PreviewOnly);
        window.ToggleSidebar();
        window.ToggleFormattingBar();
        window.ToggleChat();

        Assert.False(Find("Editor and Preview").IsChecked);
        Assert.True(Find("Preview Only").IsChecked);
        Assert.Equal(window.ShowsSidebar, Find("Pin Sidebar").IsChecked);
        Assert.True(Find("Show or Hide Formatting Bar").IsChecked);
        Assert.True(Find("Show or Hide AI Chat").IsChecked);
        window.Close();

        static IEnumerable<Avalonia.Controls.NativeMenuItem> Items(Avalonia.Controls.NativeMenu menu) =>
            menu.Items.OfType<Avalonia.Controls.NativeMenuItem>().SelectMany(i => i.Menu is { } sub ? Items(sub).Prepend(i) : [i]);
    }

    [AvaloniaFact(DisplayName = "The Help menu offers to report an issue, at the project's issues on GitHub")]
    public void ReportIssue()
    {
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();
        var menu = Avalonia.Controls.NativeMenu.GetMenu(window)!;
        var help = menu.Items.OfType<Avalonia.Controls.NativeMenuItem>().Single(i => (i.Header as string) == "Help");

        Assert.Contains(help.Menu!.Items.OfType<Avalonia.Controls.NativeMenuItem>(), i => (i.Header as string) == "Report an Issue");
        Assert.Equal("https://github.com/polhem-dev/polhem-md/issues", ProjectLinks.Issues.AbsoluteUri);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The formatting bar is hidden at first, and showing it is remembered for new windows")]
    public void FormattingBar()
    {
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();
        Assert.False(window.ActiveDocument.Editor.ShowToolbar);

        window.ToggleFormattingBar();
        Assert.True(window.ActiveDocument.Editor.ShowToolbar);
        Assert.True(workspace.Settings.ShowFormattingBar);

        var second = workspace.NewWindow();
        Assert.True(second.ActiveDocument.Editor.ShowToolbar);
        window.Close();
        second.Close();
    }

    [AvaloniaFact(DisplayName = "The document's font and size follow the settings, in the editor and the preview")]
    public void DocumentFont()
    {
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();
        Assert.Equal("Inter", window.ActiveDocument.Editor.CodeFontFamily.FamilyNames[0]);

        workspace.Settings.EditorFont = EditorFont.Mono;
        workspace.Settings.EditorFontSize = 18;
        workspace.OnSettingsChanged();

        Assert.Equal("Menlo", window.ActiveDocument.Editor.CodeFontFamily.FamilyNames[0]);
        Assert.Equal(18, Avalonia.Controls.Documents.TextElement.GetFontSize(window.ActiveDocument.Editor));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A file made with New File opens with the caret in the editor, shown beside the preview even when only the preview was")]
    public async Task NewFileFocusesEditor()
    {
        _temp.File("a.md", "a");
        var workspace = NewWorkspace(firstRun: true);
        var window = workspace.NewWindow();
        window.Show();
        window.ShowFolder(_temp.Path);

        window.Sidebar.StartNewFile("ideas");
        window.Sidebar.ConfirmNewFile();
        for (var i = 0; i < 5 && window.ActiveDocument.DocumentPath is null; i++)
        {
            await Task.Delay(20);
            Dispatcher.UIThread.RunJobs();
        }
        Dispatcher.UIThread.RunJobs();

        Assert.EndsWith("ideas.md", window.ActiveDocument.DocumentPath, StringComparison.Ordinal);
        Assert.Equal(ViewMode.Split, window.ViewMode);
        Assert.True(window.ActiveDocument.Editor.IsKeyboardFocusWithin);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The Edit menu's Undo and Redo work on the document when the editor has the caret")]
    public async Task EditMenuUndoRedo()
    {
        var path = _temp.File("a.md", "one");
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();
        await window.ActiveDocument.LoadFileAsync(path);
        window.ActiveDocument.Editor.Replace(3, 0, " two");

        window.Undo();
        Assert.Equal("one", window.ActiveDocument.Editor.Markdown);
        window.Redo();
        Assert.Equal("one two", window.ActiveDocument.Editor.Markdown);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The Edit menu's clipboard commands go to the editor when it has the focus")]
    public async Task EditMenuClipboard()
    {
        var path = _temp.File("a.md", "one two");
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();
        await window.ActiveDocument.LoadFileAsync(path);
        window.ActiveDocument.Editor.Focus();
        Dispatcher.UIThread.RunJobs();
        Assert.IsType<Polhem.Markdown.Avalonia.MarkdownEditor>(window.FocusTarget());

        window.SelectAll();
        Assert.Equal("one two", window.ActiveDocument.Editor.SelectedText);
        window.Cut();
        Assert.Equal(string.Empty, window.ActiveDocument.Editor.Markdown);
        window.Undo();
        Assert.Equal("one two", window.ActiveDocument.Editor.Markdown);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Select All and Copy from the Edit menu work in the preview, through its own commands")]
    public async Task EditMenuCopiesPreview()
    {
        var path = _temp.File("a.md", "Hello preview\n");
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();
        window.Show();
        await window.ActiveDocument.LoadFileAsync(path);
        window.SetViewMode(ViewMode.PreviewOnly);
        Dispatcher.UIThread.RunJobs();
        var text = window.ActiveDocument.Reader.Viewer!.GetVisualDescendants().OfType<Avalonia.Controls.SelectableTextBlock>().First();
        text.Focusable = true;
        text.Focus();
        Dispatcher.UIThread.RunJobs();
        Assert.IsType<Polhem.Markdown.Avalonia.MarkdownViewer>(window.FocusTarget());

        window.SelectAll();
        await window.CopyAsync();
        Dispatcher.UIThread.RunJobs();

        var copied = await Avalonia.Input.Platform.ClipboardExtensions.TryGetTextAsync(window.Clipboard!);
        Assert.Contains("Hello preview", copied, StringComparison.Ordinal);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The editor writes prose with line spacing in a reading column, and code in a monospaced font")]
    public void EditorProseLayout()
    {
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();

        Assert.True(window.ActiveDocument.Editor.LineSpacing > 1);
        Assert.True(double.IsFinite(window.ActiveDocument.Editor.TextMaxWidth));
        Assert.Equal(PolhemMd.Theme.AppFonts.Code, window.ActiveDocument.Editor.MonospaceFontFamily);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A first run shows only the preview, with the welcome, and no empty editor beside it")]
    public void FirstRun()
    {
        var workspace = NewWorkspace(firstRun: true);
        var window = workspace.NewWindow();

        Assert.Equal(ViewMode.PreviewOnly, window.ViewMode);
        Assert.True(window.ActiveDocument.ShowsWelcome);
        Assert.False(window.ActiveDocument.WelcomeAsksToType);
        window.Close();
    }

    /// <summary>
    /// A workspace whose windows show the editor beside the preview, as the tests of the editor need; or, with
    /// <paramref name="firstRun"/>, one with the settings of a first run.
    /// </summary>
    private Workspace NewWorkspace(bool firstRun = false)
    {
        var workspace = new Workspace(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        if (!firstRun)
        {
            workspace.Settings.ViewMode = ViewMode.Split;
        }
        return workspace;
    }
}
