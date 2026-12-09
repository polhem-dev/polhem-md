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
        await window.OpenFileHereAsync(a, preview: true);
        Assert.True(window.ActiveDocument.IsPreview);

        await window.OpenFileHereAsync(b, preview: true);

        Assert.Single(window.Tabs);
        Assert.Equal(Path.GetFullPath(b), window.ActiveDocument.DocumentPath);
        Assert.True(window.ActiveDocument.IsPreview);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A tab whose text was edited is kept: the next file clicked opens in a new preview tab, and nothing is saved")]
    public async Task EditedTabIsKept()
    {
        var (a, b, c) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"), _temp.File("c.md", "c"));
        var appSession = NewAppSession();
        appSession.Settings.AutoSave = false;
        var window = appSession.NewWindow();
        window.SetMode(DocumentMode.Edit);
        await window.OpenFileHereAsync(a, preview: true);
        var edited = window.ActiveDocument;
        edited.Editor.Replace(1, 0, "!");
        Dispatcher.UIThread.RunJobs();
        Assert.False(edited.IsPreview);

        await window.OpenFileHereAsync(b, preview: true);
        await window.OpenFileHereAsync(c, preview: true);

        Assert.Equal(2, window.Tabs.Count);
        Assert.Same(edited, window.Tabs[0]);
        Assert.Equal("a!", edited.Document.Text);
        Assert.Equal("a", await File.ReadAllTextAsync(a));
        Assert.Equal(Path.GetFullPath(c), window.Tabs[1].DocumentPath);
        Assert.True(window.Tabs[1].IsPreview);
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
        window.SetMode(DocumentMode.Edit);
        await window.OpenFileHereAsync(a, preview: true);

        await window.OpenFileHereAsync(a, preview: false);
        await window.OpenFileHereAsync(b, preview: true);

        Assert.Equal(["a.md", "b.md"], window.TabNames);
        Assert.Equal([false, true], window.Tabs.Select(t => t.IsPreview));
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A window has one preview tab: an empty tab that takes a file clicked takes that part from the other")]
    public async Task OnePreviewTab()
    {
        var (a, b) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"));
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.SetMode(DocumentMode.Edit);
        await window.OpenFileHereAsync(a, preview: true);
        window.NewTab();

        await window.OpenFileHereAsync(b, preview: true);

        Assert.Equal([false, true], window.Tabs.Select(t => t.IsPreview));
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A file opened with the command key held gets a tab of its own, after the one shown")]
    public async Task CommandClickAddsTab()
    {
        var (a, b) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"));
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await window.OpenFileHereAsync(a, preview: true);

        await window.OpenFileHereAsync(b, preview: false);

        Assert.Equal(2, window.Tabs.Count);
        Assert.Same(window.Tabs[1], window.ActiveDocument);
        Assert.Equal(Path.GetFullPath(a), window.Tabs[0].DocumentPath);
        Assert.Equal(Path.GetFullPath(b), window.ActiveDocument.DocumentPath);
        Assert.Equal(["a.md", "b.md"], window.TabNames);
        Assert.False(window.Tabs[0].IsVisible);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A tab is named by its file and shows the front matter title in its tooltip, while the window is named by the title, which follows the text as it is edited")]
    public async Task NamedByFrontMatterTitle()
    {
        var (post, plain) = (_temp.File("index.md", "+++\ntitle = \"Hello TOML\"\n+++\n\nBody\n"), _temp.File("b.md", "# B\n"));
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.SetMode(DocumentMode.Edit);
        await window.OpenFileHereAsync(plain, preview: true);
        await window.OpenFileHereAsync(post, preview: false);

        Assert.Equal(["b.md", "index.md"], window.TabNames);
        Assert.Equal("Hello TOML\n" + Path.GetFullPath(post), DocumentTabBar.Tip(window.ActiveDocument.Document));
        Assert.Equal(Path.GetFullPath(plain), DocumentTabBar.Tip(window.Tabs[0].Document));
        Assert.Contains("Hello TOML", window.Title, StringComparison.Ordinal);

        window.ActiveDocument.Editor.Markdown = "+++\ntitle = \"Renamed\"\n+++\n\nBody\n";

        Assert.Equal(["b.md", "index.md"], window.TabNames);
        Assert.StartsWith("Renamed\n", DocumentTabBar.Tip(window.ActiveDocument.Document), StringComparison.Ordinal);
        Assert.Contains("Renamed", window.Title, StringComparison.Ordinal);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A file already open in a tab, of any window, is shown there rather than opened again")]
    public async Task OpenFileIsShown()
    {
        var (a, b) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"));
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await window.OpenFileHereAsync(a, preview: true);
        await window.OpenFileHereAsync(b, preview: false);
        var other = appSession.NewWindow();

        await window.OpenFileHereAsync(a, preview: false);
        Assert.Equal(2, window.Tabs.Count);
        Assert.Equal(Path.GetFullPath(a), window.ActiveDocument.DocumentPath);

        await appSession.OpenFileAsync(b, other);
        Assert.Single(other.Tabs);
        Assert.True(other.ActiveDocument.IsBlank);
        Assert.Equal(Path.GetFullPath(b), window.ActiveDocument.DocumentPath);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "Files opened from the File menu, a drop or the system open in new tabs, and a new empty tab takes the first")]
    public async Task OpenedFilesGetTabs()
    {
        var (a, b) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"));
        var appSession = NewAppSession();
        var window = appSession.NewWindow();

        await appSession.OpenFileAsync(a, window);
        await appSession.OpenFileAsync(b, null);

        Assert.Single(appSession.Windows);
        Assert.Equal(["a.md", "b.md"], window.TabNames);
        Assert.All(window.Tabs, t => Assert.False(t.IsPreview));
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
        Assert.Equal(["a.md", "b.md"], window.TabNames);
        Assert.Equal(Path.GetFullPath(a), window.ActiveDocument.DocumentPath);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "Files a later start of the app hands over open in tabs, and the minimized window comes back to the front")]
    public async Task OpensFilesFromLaterStart()
    {
        var a = _temp.File("a.md", "a");
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.WindowState = WindowState.Minimized;

        await appSession.OnStartedAgainAsync([a]);

        Assert.Single(appSession.Windows);
        Assert.Equal(["a.md"], window.TabNames);
        Assert.Equal(WindowState.Normal, window.WindowState);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A later start of the app without files brings the minimized window back and opens nothing")]
    public async Task LaterStartWithoutFiles()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        var tabs = window.TabNames.ToList();
        window.WindowState = WindowState.Minimized;

        await appSession.OnStartedAgainAsync([Path.Combine(_temp.Path, "missing.md")]);

        Assert.Single(appSession.Windows);
        Assert.Equal(tabs, window.TabNames);
        Assert.Equal(WindowState.Normal, window.WindowState);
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
        Assert.Equal(["a.md"], window.TabNames);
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
        Assert.True(window.ActiveDocument.IsBlank);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A new document with text keeps its tab, and the file clicked opens in a new one")]
    public async Task UntitledKeepsTab()
    {
        var a = _temp.File("a.md", "a");
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.ActiveDocument.Editor.Markdown = "draft";
        Dispatcher.UIThread.RunJobs();

        await window.OpenFileHereAsync(a, preview: true);

        Assert.Equal(2, window.Tabs.Count);
        Assert.Equal("draft", window.Tabs[0].Document.Text);
        Assert.Equal(Path.GetFullPath(a), window.ActiveDocument.DocumentPath);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "Closing a tab saves its changes, and closing the last one leaves a new, empty document")]
    public async Task CloseTabSaves()
    {
        var a = _temp.File("a.md", "a");
        var appSession = NewAppSession();
        appSession.Settings.AutoSave = true;
        var window = appSession.NewWindow();
        await window.OpenFileHereAsync(a, preview: true);
        window.ActiveDocument.Editor.Replace(1, 0, "b");
        Dispatcher.UIThread.RunJobs();

        Assert.True(await window.CloseTabAsync(window.ActiveDocument));

        Assert.Equal("ab", await File.ReadAllTextAsync(a));
        Assert.Single(window.Tabs);
        Assert.True(window.ActiveDocument.IsBlank);
        Assert.Contains(window, appSession.Windows);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "Moving between tabs goes round at the ends, and closing the tab shown shows the next")]
    public async Task MoveBetweenTabs()
    {
        var (a, b, c) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"), _temp.File("c.md", "c"));
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await appSession.OpenFileAsync(a, window);
        await appSession.OpenFileAsync(b, window);
        await appSession.OpenFileAsync(c, window);

        window.ShowNextTab(1);
        Assert.Same(window.Tabs[0], window.ActiveDocument);
        window.ShowNextTab(-1);
        Assert.Same(window.Tabs[2], window.ActiveDocument);

        window.ShowTab(window.Tabs[1]);
        await window.CloseTabAsync(window.ActiveDocument);
        Assert.Equal(["a.md", "c.md"], window.TabNames);
        Assert.Equal(Path.GetFullPath(c), window.ActiveDocument.DocumentPath);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "Tabs of files with the same name show their folders")]
    public async Task SameNames()
    {
        var one = _temp.File(Path.Combine("one", "README.md"), "1");
        var two = _temp.File(Path.Combine("two", "README.md"), "2");
        var appSession = NewAppSession();
        var window = appSession.NewWindow();

        await appSession.OpenFileAsync(one, window);
        await appSession.OpenFileAsync(two, window);

        Assert.Equal(["README.md — one", "README.md — two"], window.TabNames);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A file included in the chat is sent as its tab has it, unsaved text and all")]
    public async Task ReferencesReadOtherTabs()
    {
        var (a, b) = (_temp.File("a.md", "a"), _temp.File("b.md", "saved"));
        var appSession = NewAppSession();
        appSession.Settings.AutoSave = false;
        var window = appSession.NewWindow();
        window.ShowFolder(_temp.Path);
        await appSession.OpenFileAsync(b, window);
        window.ActiveDocument.Editor.Markdown = "not saved";
        Dispatcher.UIThread.RunJobs();
        await window.OpenFileHereAsync(a, preview: false);
        window.Sidebar.SetIncluded(Path.GetFullPath(b), true);

        var references = ((IDocumentHost)window.ActiveDocument).ReferenceDocuments();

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
        await appSession.OpenFileAsync(a, window);
        await window.ChatPanel.UpdateModelAsync();
        var asking = window.ActiveDocument;
        var runner = window.ChatPanel.Runner!;

        var reply = runner.SendAsync("Make it shorter");
        var other = window.NewTab();
        Assert.NotSame(runner, window.ChatPanel.Runner);
        model.Release();
        await reply;
        Dispatcher.UIThread.RunJobs();

        Assert.Same(other, window.ActiveDocument);
        Assert.Equal("This is short.", Assert.Single(asking.Review.Pending()).Replacement);
        Assert.Empty(other.Review.Pending());
        Assert.Equal("Done.", runner.Conversation.History.Last(m => m.Role == ChatRole.Assistant).Text);

        window.ShowTab(asking);
        Assert.Same(runner, window.ChatPanel.Runner);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A tab goes back to the document it showed before and forward again, and a new document cuts off the way forward")]
    public async Task BackAndForward()
    {
        var (a, b, c) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"), _temp.File("c.md", "c"));
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await window.OpenFileHereAsync(a, preview: true);
        Assert.False(window.ActiveDocument.CanGoBack);
        await window.OpenFileHereAsync(b, preview: true);
        Assert.True(window.ActiveDocument.CanGoBack);

        await window.ActiveDocument.GoAsync(forward: false);
        Assert.Equal(Path.GetFullPath(a), window.ActiveDocument.DocumentPath);
        Assert.False(window.ActiveDocument.CanGoBack);
        Assert.True(window.ActiveDocument.CanGoForward);

        await window.ActiveDocument.GoAsync(forward: true);
        Assert.Equal(Path.GetFullPath(b), window.ActiveDocument.DocumentPath);

        await window.ActiveDocument.GoAsync(forward: false);
        await window.OpenFileHereAsync(c, preview: true);
        Assert.False(window.ActiveDocument.CanGoForward);
        await window.ActiveDocument.GoAsync(forward: false);
        Assert.Equal(Path.GetFullPath(a), window.ActiveDocument.DocumentPath);
        Assert.Single(window.Tabs);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "Going back saves the changes of the document left")]
    public async Task BackSaves()
    {
        var (a, b) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"));
        var appSession = NewAppSession();
        appSession.Settings.AutoSave = false;
        var window = appSession.NewWindow();
        await window.OpenFileHereAsync(a, preview: true);
        await window.OpenFileHereAsync(b, preview: true);
        window.ActiveDocument.Editor.Replace(1, 0, "!");
        Dispatcher.UIThread.RunJobs();

        await window.ActiveDocument.GoAsync(forward: false);

        Assert.Equal("b!", await File.ReadAllTextAsync(b));
        Assert.Equal(Path.GetFullPath(a), window.ActiveDocument.DocumentPath);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "Going back to a document open in another tab shows that tab")]
    public async Task BackToOpenTab()
    {
        var (a, b) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"));
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await window.OpenFileHereAsync(a, preview: true);
        await window.OpenFileHereAsync(b, preview: true);
        var first = window.ActiveDocument;
        await window.OpenFileHereAsync(a, preview: false);
        window.ShowTab(first);

        await first.GoAsync(forward: false);

        Assert.Same(window.Tabs[1], window.ActiveDocument);
        Assert.Equal(Path.GetFullPath(b), first.DocumentPath);
        Assert.Equal(2, window.Tabs.Count);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "The Window menu lists the tabs of every window, the one shown checked, and follows them")]
    public async Task WindowMenu()
    {
        var (a, b) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"));
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await appSession.OpenFileAsync(a, window);
        var other = appSession.NewWindow();
        await appSession.OpenFileAsync(b, other);
        await window.OpenFileHereAsync(b, preview: true);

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
        window.SetMode(DocumentMode.Read);
        Assert.False(window.ShowsTabBar);
        await window.OpenFileHereAsync(a, preview: true);

        await window.OpenFileHereAsync(b, preview: false);
        await appSession.OpenFileAsync(c, window);

        Assert.Single(window.Tabs);
        Assert.Equal(Path.GetFullPath(c), window.ActiveDocument.DocumentPath);
        await window.ActiveDocument.GoAsync(forward: false);
        Assert.Equal(Path.GetFullPath(b), window.ActiveDocument.DocumentPath);

        window.SetMode(DocumentMode.Edit);
        Assert.True(window.ShowsTabBar);
        await appSession.OpenFileAsync(a, window);
        Assert.Equal(2, window.Tabs.Count);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A new document from Read switches to Edit and opens in a new tab")]
    public async Task NewDocumentFromRead()
    {
        var a = _temp.File("a.md", "a");
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await window.OpenFileHereAsync(a, preview: true);
        window.SetMode(DocumentMode.Read);

        window.NewDocument();

        Assert.Equal(DocumentMode.Edit, window.Mode);
        Assert.Equal(2, window.Tabs.Count);
        Assert.True(window.ActiveDocument.IsBlank);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "Cmd+1 to Cmd+8 show the tab at that place and Cmd+9 the last, in Edit only, as do the keys to the next tab")]
    public async Task TabNumbers()
    {
        var (a, b, c) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"), _temp.File("c.md", "c"));
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await appSession.OpenFileAsync(a, window);
        await appSession.OpenFileAsync(b, window);
        await appSession.OpenFileAsync(c, window);

        window.ShowTabNumber(1);
        Assert.Same(window.Tabs[0], window.ActiveDocument);
        window.ShowTabNumber(9);
        Assert.Same(window.Tabs[2], window.ActiveDocument);
        window.ShowTabNumber(5);
        Assert.Same(window.Tabs[2], window.ActiveDocument);
        Assert.Equal(9, window.KeyBindings.Count(k => k.Gesture is { } g && g.Key is >= Avalonia.Input.Key.D1 and <= Avalonia.Input.Key.D9));

        window.SetMode(DocumentMode.Read);
        window.ShowTabNumber(1);
        window.ShowNextTab(1);
        Assert.Same(window.Tabs[2], window.ActiveDocument);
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
