using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

/// <summary>The windows and tabs open when the app quits, opened again in the next run.</summary>
public sealed class RestoreTabsTests : IDisposable
{
    private const string Page = "https://example.test/notes.md";

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "The next run opens every window's tabs again, with its mode, the tab shown, each tab's preview and the preview tab")]
    public async Task QuitAndRestore()
    {
        var (a, b) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"));
        var appSession = NewAppSession();
        var first = appSession.NewWindow();
        first.SetMode(DocumentMode.Edit);
        await appSession.OpenFileAsync(a, first);
        await first.OpenFileHereAsync(b, preview: true);
        first.ToggleSplitPreview();
        first.NewTab().Editor.Markdown = "never saved";
        first.ShowTab(first.Tabs[0]);
        var second = appSession.NewWindow();
        await appSession.OpenAddressAsync(new Uri(Page), second);

        Quit(appSession);
        var next = NewAppSession();
        await next.RestoreWindowsAsync();

        Assert.Equal(2, next.Windows.Count);
        var restored = next.Windows[0];
        Assert.Equal(DocumentMode.Edit, restored.Mode);
        Assert.Equal(["a.md", "b.md"], restored.TabNames);
        Assert.Same(restored.Tabs[0], restored.ActiveDocument);
        Assert.True(restored.Tabs[0].SplitPreview);
        Assert.False(restored.Tabs[1].SplitPreview);
        Assert.Equal([false, true], restored.Tabs.Select(t => t.IsPreview));
        Assert.Equal(DocumentMode.Read, next.Windows[1].Mode);
        Assert.Equal(new Uri(Page), next.Windows[1].ActiveDocument.Document.Address);
        CloseAll(next);
    }

    [AvaloniaFact(DisplayName = "A window the user closes is not opened again, while the last one to close keeps its tabs")]
    public async Task ClosedWindowForgotten()
    {
        var (a, b) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"));
        var appSession = NewAppSession();
        var first = appSession.NewWindow();
        await appSession.OpenFileAsync(a, first);
        var second = appSession.NewWindow();
        await appSession.OpenFileAsync(b, second);

        first.Close();
        Assert.Equal(Path.GetFullPath(b), Assert.Single(Assert.Single(appSession.Settings.OpenWindows).Tabs).Path);
        second.Close();
        Assert.Equal(Path.GetFullPath(b), Assert.Single(Assert.Single(appSession.Settings.OpenWindows).Tabs).Path);

        var next = NewAppSession();
        await next.RestoreWindowsAsync();
        Assert.Equal(["b.md"], Assert.Single(next.Windows).TabNames);
        CloseAll(next);
    }

    [AvaloniaFact(DisplayName = "A file deleted since, or a web page that cannot be read, is left out without a message")]
    public async Task UnreadableLeftOut()
    {
        var (a, gone) = (_temp.File("a.md", "a"), _temp.File("gone.md", "gone"));
        var appSession = NewAppSession();
        appSession.Settings.OpenWindows =
        [
            new SavedWindow
            {
                Mode = DocumentMode.Edit,
                Tabs = [new SavedTab { Path = gone }, new SavedTab { Address = new Uri("https://example.test/missing.md") }, new SavedTab { Path = a }],
                ActiveTab = 0,
            },
        ];
        File.Delete(gone);

        await appSession.RestoreWindowsAsync();

        var window = Assert.Single(appSession.Windows);
        Assert.Equal(["a.md"], window.TabNames);
        Assert.Equal(Path.GetFullPath(a), window.ActiveDocument.DocumentPath);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A file's tab keeps a bookmark on macOS, which opens the file again after it was renamed")]
    public async Task RenamedFileFoundThroughBookmark()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Only macOS has bookmarks.");
        var a = _temp.File("a.md", "a");
        var appSession = NewAppSession();
        await appSession.OpenFileAsync(a, appSession.NewWindow());

        Quit(appSession);
        Assert.NotNull(Assert.Single(Assert.Single(appSession.Settings.OpenWindows).Tabs).Bookmark);
        File.Move(a, Path.Combine(_temp.Path, "renamed.md"));
        var next = NewAppSession();
        await next.RestoreWindowsAsync();

        Assert.Equal(["renamed.md"], Assert.Single(next.Windows).TabNames);
        CloseAll(next);
    }

    [AvaloniaFact(DisplayName = "Nothing is opened again when no tab had a document to open")]
    public void NothingToRestore()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.ActiveDocument.Editor.Markdown = "never saved";
        Dispatcher.UIThread.RunJobs();

        Quit(appSession);

        Assert.Empty(appSession.Settings.OpenWindows);
        Assert.False(NewAppSession().RestoreWindows());
    }

    /// <summary>Quits as the app does: every window's tabs are kept, and then the windows close.</summary>
    private static void Quit(AppSession appSession)
    {
        appSession.OnQuitting();
        CloseAll(appSession);
    }

    private static void CloseAll(AppSession appSession)
    {
        foreach (var window in appSession.Windows.ToList())
        {
            window.Close();
        }
    }

    private AppSession NewAppSession()
    {
        var appSession = new AppSession(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        appSession.Http = new FakeHttpHandler().Text(Page, "# Notes\n").Client();
        return appSession;
    }
}
