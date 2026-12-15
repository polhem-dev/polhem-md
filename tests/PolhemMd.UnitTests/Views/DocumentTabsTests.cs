using System.Runtime.CompilerServices;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Microsoft.Extensions.AI;
using PolhemMd.AI;
using PolhemMd.Credentials;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class DocumentTabsTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "A file clicked in the sidebar opens in the preview tab, which the next file clicked takes, without adding a tab")]
    public async Task ClickReplaces()
    {
        var (a, b) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"));
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await window.Workbench.OpenFileHereAsync(a, preview: true);
        Assert.True(window.Workbench.ActiveDocument.IsPreview);

        await window.Workbench.OpenFileHereAsync(b, preview: true);

        Assert.Single(window.Workbench.Tabs);
        Assert.Equal(Path.GetFullPath(b), window.Workbench.ActiveDocument.DocumentPath);
        Assert.True(window.Workbench.ActiveDocument.IsPreview);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A tab whose text was edited is kept: the next file clicked opens in a new preview tab, and nothing is saved")]
    public async Task EditedTabIsKept()
    {
        var (a, b, c) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"), _temp.File("c.md", "c"));
        var appSession = NewAppSession();
        appSession.Settings.AutoSave = false;
        var window = appSession.NewWindow();
        window.Workbench.SetMode(DocumentMode.Edit);
        await window.Workbench.OpenFileHereAsync(a, preview: true);
        var edited = window.Workbench.ActiveDocument;
        edited.Editor.Replace(1, 0, "!");
        Dispatcher.UIThread.RunJobs();
        Assert.False(edited.IsPreview);

        await window.Workbench.OpenFileHereAsync(b, preview: true);
        await window.Workbench.OpenFileHereAsync(c, preview: true);

        Assert.Equal(2, window.Workbench.Tabs.Count);
        Assert.Same(edited, window.Workbench.Tabs[0]);
        Assert.Equal("a!", edited.Document.Text);
        Assert.Equal("a", await File.ReadAllTextAsync(a));
        Assert.Equal(Path.GetFullPath(c), window.Workbench.Tabs[1].DocumentPath);
        Assert.True(window.Workbench.Tabs[1].IsPreview);
        edited.Editor.Markdown = "a";
        Dispatcher.UIThread.RunJobs();
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A file opened again in a tab of its own, as a double click does, keeps the preview tab it shows in")]
    public async Task DoubleClickKeeps()
    {
        var (a, b) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"));
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.Workbench.SetMode(DocumentMode.Edit);
        await window.Workbench.OpenFileHereAsync(a, preview: true);

        await window.Workbench.OpenFileHereAsync(a, preview: false);
        await window.Workbench.OpenFileHereAsync(b, preview: true);

        Assert.Equal(["a.md", "b.md"], window.Workbench.TabNames);
        Assert.Equal([false, true], window.Workbench.Tabs.Select(t => t.IsPreview));
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A window has one preview tab: an empty tab that takes a file clicked takes that part from the other")]
    public async Task OnePreviewTab()
    {
        var (a, b) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"));
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.Workbench.SetMode(DocumentMode.Edit);
        await window.Workbench.OpenFileHereAsync(a, preview: true);
        window.Workbench.NewTab();

        await window.Workbench.OpenFileHereAsync(b, preview: true);

        Assert.Equal([false, true], window.Workbench.Tabs.Select(t => t.IsPreview));
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A file opened with the command key held gets a tab of its own, after the one shown")]
    public async Task CommandClickAddsTab()
    {
        var (a, b) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"));
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await window.Workbench.OpenFileHereAsync(a, preview: true);

        await window.Workbench.OpenFileHereAsync(b, preview: false);

        Assert.Equal(2, window.Workbench.Tabs.Count);
        Assert.Same(window.Workbench.Tabs[1], window.Workbench.ActiveDocument);
        Assert.Equal(Path.GetFullPath(a), window.Workbench.Tabs[0].DocumentPath);
        Assert.Equal(Path.GetFullPath(b), window.Workbench.ActiveDocument.DocumentPath);
        Assert.Equal(["a.md", "b.md"], window.Workbench.TabNames);
        Assert.False(window.Workbench.Tabs[0].IsVisible);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A tab is named by its file and shows the front matter title in its tooltip, while the window is named by the title, which follows the text as it is edited")]
    public async Task NamedByFrontMatterTitle()
    {
        var (post, plain) = (_temp.File("index.md", "+++\ntitle = \"Hello TOML\"\n+++\n\nBody\n"), _temp.File("b.md", "# B\n"));
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.Workbench.SetMode(DocumentMode.Edit);
        await window.Workbench.OpenFileHereAsync(plain, preview: true);
        await window.Workbench.OpenFileHereAsync(post, preview: false);

        Assert.Equal(["b.md", "index.md"], window.Workbench.TabNames);
        Assert.Equal("Hello TOML\n" + Path.GetFullPath(post), DocumentTabBar.Tip(window.Workbench.ActiveDocument.Document));
        Assert.Equal(Path.GetFullPath(plain), DocumentTabBar.Tip(window.Workbench.Tabs[0].Document));
        Assert.Contains("Hello TOML", window.Title, StringComparison.Ordinal);

        window.Workbench.ActiveDocument.Editor.Markdown = "+++\ntitle = \"Renamed\"\n+++\n\nBody\n";

        Assert.Equal(["b.md", "index.md"], window.Workbench.TabNames);
        Assert.StartsWith("Renamed\n", DocumentTabBar.Tip(window.Workbench.ActiveDocument.Document), StringComparison.Ordinal);
        Assert.Contains("Renamed", window.Title, StringComparison.Ordinal);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A file already open in a tab, of any window, is shown there rather than opened again")]
    public async Task OpenFileIsShown()
    {
        var (a, b) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"));
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await window.Workbench.OpenFileHereAsync(a, preview: true);
        await window.Workbench.OpenFileHereAsync(b, preview: false);
        var other = appSession.NewWindow();

        await window.Workbench.OpenFileHereAsync(a, preview: false);
        Assert.Equal(2, window.Workbench.Tabs.Count);
        Assert.Equal(Path.GetFullPath(a), window.Workbench.ActiveDocument.DocumentPath);

        await appSession.OpenFileAsync(b, other.Workbench);
        Assert.Single(other.Workbench.Tabs);
        Assert.True(other.Workbench.ActiveDocument.IsBlank);
        Assert.Equal(Path.GetFullPath(b), window.Workbench.ActiveDocument.DocumentPath);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "Files opened from the File menu, a drop or the system open in new tabs, and a new empty tab takes the first")]
    public async Task OpenedFilesGetTabs()
    {
        var (a, b) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"));
        var appSession = NewAppSession();
        var window = appSession.NewWindow();

        await appSession.OpenFileAsync(a, window.Workbench);
        await appSession.OpenFileAsync(b, null);

        Assert.Single(appSession.Windows);
        Assert.Equal(["a.md", "b.md"], window.Workbench.TabNames);
        Assert.All(window.Workbench.Tabs, t => Assert.False(t.IsPreview));
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "Files the system hands the app open in tabs of the window used last, and paths that are not files are skipped")]
    public async Task OpensFilesFromSystem()
    {
        var (a, b) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"));
        var appSession = NewAppSession();
        var window = appSession.NewWindow();

        await appSession.OpenFromSystemAsync([a, Path.Combine(Path.GetDirectoryName(a)!, "missing.md"), b]);
        await appSession.OpenFromSystemAsync([a]);

        Assert.Single(appSession.Windows);
        Assert.Equal(["a.md", "b.md"], window.Workbench.TabNames);
        Assert.Equal(Path.GetFullPath(a), window.Workbench.ActiveDocument.DocumentPath);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "Files a later start of the app hands over open in tabs, and the minimized window comes back maximized, as it was")]
    public async Task OpensFilesFromLaterStart()
    {
        var a = _temp.File("a.md", "a");
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.WindowState = WindowState.Minimized;

        await appSession.OnStartedAgainAsync([a]);

        Assert.Single(appSession.Windows);
        Assert.Equal(["a.md"], window.Workbench.TabNames);
        Assert.Equal(WindowState.Maximized, window.WindowState);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A new window opens maximized")]
    public void NewWindowOpensMaximized()
    {
        var appSession = NewAppSession();

        var window = appSession.NewWindow();

        Assert.Equal(WindowState.Maximized, window.WindowState);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A window at a restored size larger than its screen is brought inside the screen's work area")]
    public void RestoredWindowLargerThanScreenIsFitted()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        var screen = window.Screens.ScreenFromWindow(window)!;
        var workArea = screen.WorkingArea;
        window.WindowState = WindowState.Normal;
        window.Width = workArea.Width / screen.Scaling + 400;
        window.Height = workArea.Height / screen.Scaling + 300;
        window.Position = new Avalonia.PixelPoint(workArea.X - 50, workArea.Y - 60);
        Dispatcher.UIThread.RunJobs();

        window.FitRestoredBoundsToScreen();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(workArea.Width / screen.Scaling, window.Width);
        Assert.Equal(workArea.Height / screen.Scaling, window.Height);
        Assert.Equal(workArea.Position, window.Position);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A maximized window is left as it is by the fitting of restored bounds")]
    public void MaximizedWindowIsNotFitted()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        var (width, height) = (window.Width, window.Height);

        window.FitRestoredBoundsToScreen();

        Assert.Equal(WindowState.Maximized, window.WindowState);
        Assert.Equal((width, height), (window.Width, window.Height));
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A window minimized from its restored size comes back at that size")]
    public async Task MinimizedRestoredWindowComesBackRestored()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.WindowState = WindowState.Normal;
        window.WindowState = WindowState.Minimized;

        await appSession.OnStartedAgainAsync([]);

        Assert.Equal(WindowState.Normal, window.WindowState);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A later start of the app without files brings the minimized window back and opens nothing")]
    public async Task LaterStartWithoutFiles()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        var tabs = window.Workbench.TabNames.ToList();
        window.WindowState = WindowState.Minimized;

        await appSession.OnStartedAgainAsync([Path.Combine(_temp.Path, "missing.md")]);

        Assert.Single(appSession.Windows);
        Assert.Equal(tabs, window.Workbench.TabNames);
        Assert.Equal(WindowState.Maximized, window.WindowState);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A later start of the app opens a window when none is open")]
    public async Task LaterStartWithoutWindows()
    {
        var appSession = NewAppSession();

        await appSession.OnStartedAgainAsync([]);

        Assert.Single(appSession.Windows);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "At start the files on the command line open in the new window, and paths that are not files are skipped")]
    public async Task StartsWithCommandLineFiles()
    {
        var a = _temp.File("a.md", "a");
        var appSession = NewAppSession();

        await appSession.StartAsync([a, Path.Combine(_temp.Path, "missing.md")]);

        var window = Assert.Single(appSession.Windows);
        Assert.Equal(["a.md"], window.Workbench.TabNames);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "At start without files or windows to restore a new window opens, and activations without files open nothing")]
    public async Task StartsEmptyAndIgnoresOtherActivations()
    {
        var appSession = NewAppSession();

        await appSession.StartAsync([]);
        await appSession.OnActivatedAsync(new ActivatedEventArgs(ActivationKind.Reopen));
        await appSession.OnActivatedAsync(new FileActivatedEventArgs([]));

        var window = Assert.Single(appSession.Windows);
        Assert.True(window.Workbench.ActiveDocument.IsBlank);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A new document with text keeps its tab, and the file clicked opens in a new one")]
    public async Task UntitledKeepsTab()
    {
        var a = _temp.File("a.md", "a");
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.Workbench.ActiveDocument.Editor.Markdown = "draft";
        Dispatcher.UIThread.RunJobs();

        await window.Workbench.OpenFileHereAsync(a, preview: true);

        Assert.Equal(2, window.Workbench.Tabs.Count);
        Assert.Equal("draft", window.Workbench.Tabs[0].Document.Text);
        Assert.Equal(Path.GetFullPath(a), window.Workbench.ActiveDocument.DocumentPath);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "Closing a tab saves its changes, and closing the last one leaves a new, empty document")]
    public async Task CloseTabSaves()
    {
        var a = _temp.File("a.md", "a");
        var appSession = NewAppSession();
        appSession.Settings.AutoSave = true;
        var window = appSession.NewWindow();
        await window.Workbench.OpenFileHereAsync(a, preview: true);
        window.Workbench.ActiveDocument.Editor.Replace(1, 0, "b");
        Dispatcher.UIThread.RunJobs();

        Assert.True(await window.Workbench.CloseTabAsync(window.Workbench.ActiveDocument));

        Assert.Equal("ab", await File.ReadAllTextAsync(a));
        Assert.Single(window.Workbench.Tabs);
        Assert.True(window.Workbench.ActiveDocument.IsBlank);
        Assert.Contains(window, appSession.Windows);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "Changes count as lost on closing until auto-save writes them, and always in a new document")]
    public async Task ChangesToLose()
    {
        var a = _temp.File("a.md", "a");
        var appSession = NewAppSession();
        appSession.Settings.AutoSave = true;
        var window = appSession.NewWindow();
        await window.Workbench.OpenFileHereAsync(a, preview: false);
        var file = window.Workbench.ActiveDocument;
        Assert.False(appSession.HasChangesToLose());

        file.Editor.Replace(1, 0, "b");
        Dispatcher.UIThread.RunJobs();
        Assert.True(appSession.HasChangesToLose());
        file.FlushAutoSave();
        Assert.False(appSession.HasChangesToLose());

        var draft = window.Workbench.NewTab();
        draft.Editor.Markdown = "new";
        Dispatcher.UIThread.RunJobs();
        Assert.True(appSession.HasChangesToLose());
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "Moving between tabs goes round at the ends, and closing the tab shown shows the next")]
    public async Task MoveBetweenTabs()
    {
        var (a, b, c) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"), _temp.File("c.md", "c"));
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await appSession.OpenFileAsync(a, window.Workbench);
        await appSession.OpenFileAsync(b, window.Workbench);
        await appSession.OpenFileAsync(c, window.Workbench);

        window.Workbench.ShowNextTab(1);
        Assert.Same(window.Workbench.Tabs[0], window.Workbench.ActiveDocument);
        window.Workbench.ShowNextTab(-1);
        Assert.Same(window.Workbench.Tabs[2], window.Workbench.ActiveDocument);

        window.Workbench.ShowTab(window.Workbench.Tabs[1]);
        await window.Workbench.CloseTabAsync(window.Workbench.ActiveDocument);
        Assert.Equal(["a.md", "c.md"], window.Workbench.TabNames);
        Assert.Equal(Path.GetFullPath(c), window.Workbench.ActiveDocument.DocumentPath);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "Tabs of files with the same name show their folders")]
    public async Task SameNames()
    {
        var one = _temp.File(Path.Combine("one", "README.md"), "1");
        var two = _temp.File(Path.Combine("two", "README.md"), "2");
        var appSession = NewAppSession();
        var window = appSession.NewWindow();

        await appSession.OpenFileAsync(one, window.Workbench);
        await appSession.OpenFileAsync(two, window.Workbench);

        Assert.Equal(["README.md — one", "README.md — two"], window.Workbench.TabNames);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A file included in the chat is sent as its tab has it, unsaved text and all")]
    public async Task ReferencesReadOtherTabs()
    {
        var (a, b) = (_temp.File("a.md", "a"), _temp.File("b.md", "saved"));
        var appSession = NewAppSession();
        appSession.Settings.AutoSave = false;
        var window = appSession.NewWindow();
        window.Workbench.ShowFolder(_temp.Path);
        await appSession.OpenFileAsync(b, window.Workbench);
        window.Workbench.ActiveDocument.Editor.Markdown = "not saved";
        Dispatcher.UIThread.RunJobs();
        await window.Workbench.OpenFileHereAsync(a, preview: false);
        window.Workbench.Sidebar.SetIncluded(Path.GetFullPath(b), true);

        var references = ((IDocumentHost)window.Workbench.ActiveDocument).ReferenceDocuments();

        Assert.Contains("not saved", Assert.Single(references).ContextText, StringComparison.Ordinal);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A reply goes on while another tab is shown, and the edits it proposes go to the tab that asked")]
    public async Task ChatFollowsItsTab()
    {
        var a = _temp.File("a.md", "# Notes\n\nThis sentence is far too long for what it says.\n");
        var arguments = new Dictionary<string, object?>
        {
            ["edits"] = JsonSerializer.SerializeToElement(new[]
            {
                new { original = "This sentence is far too long for what it says.", replacement = "This is short." },
            }),
        };
        var model = new GatedChatClient(
            ScriptedChatClient.Call(AssistantInstructions.ProposeEditsToolName, arguments),
            ScriptedChatClient.Text("Done."));
        var appSession = NewAppSession(model);
        var window = appSession.NewWindow();
        await appSession.OpenFileAsync(a, window.Workbench);
        await window.Workbench.ChatPanel.UpdateModelAsync();
        var asking = window.Workbench.ActiveDocument;
        var runner = window.Workbench.ChatPanel.Runner!;

        var reply = runner.SendAsync("Make it shorter");
        var other = window.Workbench.NewTab();
        Assert.NotSame(runner, window.Workbench.ChatPanel.Runner);
        model.Release();
        await reply;
        Dispatcher.UIThread.RunJobs();

        Assert.Same(other, window.Workbench.ActiveDocument);
        Assert.Equal("This is short.", Assert.Single(asking.Review.Pending()).Replacement);
        Assert.Empty(other.Review.Pending());
        Assert.Equal("Done.", runner.Conversation.History.Last(m => m.Role == ChatRole.Assistant).Text);

        window.Workbench.ShowTab(asking);
        Assert.Same(runner, window.Workbench.ChatPanel.Runner);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A tab goes back to the document it showed before and forward again, and a new document cuts off the way forward")]
    public async Task BackAndForward()
    {
        var (a, b, c) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"), _temp.File("c.md", "c"));
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await window.Workbench.OpenFileHereAsync(a, preview: true);
        Assert.False(window.Workbench.ActiveDocument.CanGoBack);
        await window.Workbench.OpenFileHereAsync(b, preview: true);
        Assert.True(window.Workbench.ActiveDocument.CanGoBack);

        await window.Workbench.ActiveDocument.GoAsync(forward: false);
        Assert.Equal(Path.GetFullPath(a), window.Workbench.ActiveDocument.DocumentPath);
        Assert.False(window.Workbench.ActiveDocument.CanGoBack);
        Assert.True(window.Workbench.ActiveDocument.CanGoForward);

        await window.Workbench.ActiveDocument.GoAsync(forward: true);
        Assert.Equal(Path.GetFullPath(b), window.Workbench.ActiveDocument.DocumentPath);

        await window.Workbench.ActiveDocument.GoAsync(forward: false);
        await window.Workbench.OpenFileHereAsync(c, preview: true);
        Assert.False(window.Workbench.ActiveDocument.CanGoForward);
        await window.Workbench.ActiveDocument.GoAsync(forward: false);
        Assert.Equal(Path.GetFullPath(a), window.Workbench.ActiveDocument.DocumentPath);
        Assert.Single(window.Workbench.Tabs);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "Going back saves the changes of the document left")]
    public async Task BackSaves()
    {
        var (a, b) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"));
        var appSession = NewAppSession();
        appSession.Settings.AutoSave = false;
        var window = appSession.NewWindow();
        await window.Workbench.OpenFileHereAsync(a, preview: true);
        await window.Workbench.OpenFileHereAsync(b, preview: true);
        window.Workbench.ActiveDocument.Editor.Replace(1, 0, "!");
        Dispatcher.UIThread.RunJobs();

        await window.Workbench.ActiveDocument.GoAsync(forward: false);

        Assert.Equal("b!", await File.ReadAllTextAsync(b));
        Assert.Equal(Path.GetFullPath(a), window.Workbench.ActiveDocument.DocumentPath);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "Going back to a document open in another tab shows that tab")]
    public async Task BackToOpenTab()
    {
        var (a, b) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"));
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await window.Workbench.OpenFileHereAsync(a, preview: true);
        await window.Workbench.OpenFileHereAsync(b, preview: true);
        var first = window.Workbench.ActiveDocument;
        await window.Workbench.OpenFileHereAsync(a, preview: false);
        window.Workbench.ShowTab(first);

        await first.GoAsync(forward: false);

        Assert.Same(window.Workbench.Tabs[1], window.Workbench.ActiveDocument);
        Assert.Equal(Path.GetFullPath(b), first.DocumentPath);
        Assert.Equal(2, window.Workbench.Tabs.Count);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "The Window menu lists the tabs of every window, the one shown checked, and follows them")]
    public async Task WindowMenu()
    {
        var (a, b) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"));
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await appSession.OpenFileAsync(a, window.Workbench);
        var other = appSession.NewWindow();
        await appSession.OpenFileAsync(b, other.Workbench);
        await window.Workbench.OpenFileHereAsync(b, preview: true);

        var menu = Assert.IsType<Avalonia.Controls.NativeMenuItem>(
            Avalonia.Controls.NativeMenu.GetMenu(window)!.Items.Last(i => i is Avalonia.Controls.NativeMenuItem { Header: "Window" })).Menu!;
        var items = Tabs(menu);

        Assert.Equal(["a.md", "b.md"], items.Select(i => i.Header));
        Assert.Equal([true, false], items.Select(i => i.IsChecked));
        Assert.Single(menu.Items.OfType<Avalonia.Controls.NativeMenuItemSeparator>());

        items[1].Command!.Execute(null);
        Assert.Same(other, appSession.FindWindow(Path.GetFullPath(b)));
        other.Close();
        Assert.Equal(["a.md"], Tabs(menu).Select(i => i.Header));
        CloseAll(appSession);
    }

    private static List<Avalonia.Controls.NativeMenuItem> Tabs(Avalonia.Controls.NativeMenu menu) =>
        [.. menu.Items.OfType<Avalonia.Controls.NativeMenuItem>().Where(i => i is not Avalonia.Controls.NativeMenuItemSeparator)];

    [AvaloniaFact(DisplayName = "Read has no tab bar, and a file opened in any way takes the place of the document shown")]
    public async Task ReadReplaces()
    {
        var (a, b, c) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"), _temp.File("c.md", "c"));
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.Workbench.SetMode(DocumentMode.Read);
        Assert.False(window.Workbench.ShowsTabBar);
        await window.Workbench.OpenFileHereAsync(a, preview: true);

        await window.Workbench.OpenFileHereAsync(b, preview: false);
        await appSession.OpenFileAsync(c, window.Workbench);

        Assert.Single(window.Workbench.Tabs);
        Assert.Equal(Path.GetFullPath(c), window.Workbench.ActiveDocument.DocumentPath);
        await window.Workbench.ActiveDocument.GoAsync(forward: false);
        Assert.Equal(Path.GetFullPath(b), window.Workbench.ActiveDocument.DocumentPath);

        window.Workbench.SetMode(DocumentMode.Edit);
        Assert.True(window.Workbench.ShowsTabBar);
        await appSession.OpenFileAsync(a, window.Workbench);
        Assert.Equal(2, window.Workbench.Tabs.Count);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A new document from Read switches to Edit and opens in a new tab")]
    public async Task NewDocumentFromRead()
    {
        var a = _temp.File("a.md", "a");
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await window.Workbench.OpenFileHereAsync(a, preview: true);
        window.Workbench.SetMode(DocumentMode.Read);

        window.Workbench.NewDocument();

        Assert.Equal(DocumentMode.Edit, window.Workbench.Mode);
        Assert.Equal(2, window.Workbench.Tabs.Count);
        Assert.True(window.Workbench.ActiveDocument.IsBlank);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "Cmd+1 to Cmd+8 show the tab at that place and Cmd+9 the last, in Edit only, as do the keys to the next tab")]
    public async Task TabNumbers()
    {
        var (a, b, c) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"), _temp.File("c.md", "c"));
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await appSession.OpenFileAsync(a, window.Workbench);
        await appSession.OpenFileAsync(b, window.Workbench);
        await appSession.OpenFileAsync(c, window.Workbench);

        window.Workbench.ShowTabNumber(1);
        Assert.Same(window.Workbench.Tabs[0], window.Workbench.ActiveDocument);
        window.Workbench.ShowTabNumber(9);
        Assert.Same(window.Workbench.Tabs[2], window.Workbench.ActiveDocument);
        window.Workbench.ShowTabNumber(5);
        Assert.Same(window.Workbench.Tabs[2], window.Workbench.ActiveDocument);
        Assert.Equal(9, window.KeyBindings.Count(k => k.Gesture is { } g && g.Key is >= Avalonia.Input.Key.D1 and <= Avalonia.Input.Key.D9));

        window.Workbench.SetMode(DocumentMode.Read);
        window.Workbench.ShowTabNumber(1);
        window.Workbench.ShowNextTab(1);
        Assert.Same(window.Workbench.Tabs[2], window.Workbench.ActiveDocument);
        CloseAll(appSession);
    }

    private AppSession NewAppSession(IChatClient? client = null)
    {
        var appSession = new AppSession(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        appSession.Settings.Mode = DocumentMode.Edit;
        if (client is not null)
        {
            appSession.Settings.Models = [new ModelSettings { Name = "Test", BaseUrl = "http://localhost:1/v1", ModelName = "test" }];
            appSession.CreateChatClient = (_, _) => client.AsBuilder().UseFunctionInvocation().Build();
        }
        return appSession;
    }

    private static void CloseAll(AppSession appSession)
    {
        foreach (var window in appSession.Windows.ToList())
        {
            window.Close();
        }
    }

    /// <summary>A model whose first reply waits until <see cref="Release"/>, so a test can act while it is on its way.</summary>
    private sealed class GatedChatClient(params ChatResponseUpdate[][] replies) : IChatClient
    {
        private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _next;

        public void Release() => _gate.TrySetResult();

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            GetStreamingResponseAsync(messages, options, cancellationToken).ToChatResponseAsync(cancellationToken);

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await _gate.Task.WaitAsync(cancellationToken);
            foreach (var update in replies[Math.Min(_next++, replies.Length - 1)])
            {
                yield return update;
            }
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
