using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using PolhemMd.Credentials;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

/// <summary>File > Open Recent: the documents opened lately, in every window's menu.</summary>
public sealed class RecentDocumentsTests : IDisposable
{
    private const string Page = "https://example.test/notes.md";

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "Every way a document opens lists it, the latest first, and a new document never saved is not listed")]
    public async Task OpeningLists()
    {
        var (a, b) = (_temp.File("a.md", "a"), _temp.File("b.md", "[b](a.md)"));
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.Workbench.SetMode(DocumentMode.Edit);

        await appSession.OpenFileAsync(a, window.Workbench);
        await window.Workbench.OpenFileHereAsync(b, preview: false);
        await appSession.OpenAddressAsync(new Uri(Page), window.Workbench);
        window.Workbench.NewTab().Editor.Markdown = "never saved";

        Assert.Equal([Page, Path.GetFullPath(b), Path.GetFullPath(a)], appSession.Settings.RecentDocuments.Select(RecentDocumentList.FullName));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Save As lists the document under its new name")]
    public async Task SaveAsLists()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.Workbench.ActiveDocument.Editor.Markdown = "new";
        var path = Path.Combine(_temp.Path, "saved.md");

        Assert.True(await window.Workbench.ActiveDocument.SaveAsAsync(path));

        Assert.Equal(Path.GetFullPath(path), Assert.Single(appSession.Settings.RecentDocuments).Path);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The tabs of the last run opening again leave the list as it was")]
    public async Task RestoreLeavesList()
    {
        var (a, b) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"));
        var appSession = NewAppSession();
        appSession.Settings.RecentDocuments = [new RecentDocument { Path = a }, new RecentDocument { Path = b }];
        appSession.Settings.OpenWindows = [new SavedWindow { Mode = DocumentMode.Edit, Tabs = [new SavedTab { Path = b }, new SavedTab { Path = a }] }];

        await appSession.RestoreWindowsAsync();

        Assert.Equal([a, b], appSession.Settings.RecentDocuments.Select(d => d.Path));
        Close(appSession);
    }

    [AvaloniaFact(DisplayName = "Every window's Open Recent follows a document opened in any of them, and Clear Menu empties and disables it")]
    public async Task MenuInEveryWindow()
    {
        var a = _temp.File("a.md", "a");
        var appSession = NewAppSession();
        var first = appSession.NewWindow();
        var second = appSession.NewWindow();
        Assert.False(RecentMenu(first).IsEnabled);

        await appSession.OpenFileAsync(a, second.Workbench);

        foreach (var window in new[] { first, second })
        {
            var menu = RecentMenu(window);
            Assert.True(menu.IsEnabled);
            var items = menu.Menu!.Items;
            Assert.Equal("a.md", ((NativeMenuItem)items[0]).Header);
            Assert.Equal(Path.GetFullPath(a), ((NativeMenuItem)items[0]).ToolTip);
            Assert.IsType<NativeMenuItemSeparator>(items[1]);
            Assert.Equal(Loc.T(nameof(Strings.MenuItem_ClearRecent)), ((NativeMenuItem)items[^1]).Header);
        }

        ((NativeMenuItem)RecentMenu(first).Menu!.Items[^1]).Command!.Execute(null);

        Assert.Empty(appSession.Settings.RecentDocuments);
        Assert.False(RecentMenu(second).IsEnabled);
        Close(appSession);
    }

    [AvaloniaFact(DisplayName = "Choosing a document opens it in the empty tab shown, or shows the tab that has it open")]
    public async Task OpensOrShows()
    {
        var (a, b) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"));
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.Workbench.SetMode(DocumentMode.Edit);
        await appSession.OpenFileAsync(a, window.Workbench);
        await appSession.OpenFileAsync(b, window.Workbench);
        window.Workbench.ShowTab(window.Workbench.Tabs[1]);
        var recentA = appSession.Settings.RecentDocuments.Single(d => d.Path == Path.GetFullPath(a));

        await appSession.OpenRecentAsync(recentA, window.Workbench);
        Assert.Same(window.Workbench.Tabs[0], window.Workbench.ActiveDocument);

        var other = appSession.NewWindow();
        await window.Workbench.CloseTabAsync(window.Workbench.Tabs[0]);
        await appSession.OpenRecentAsync(recentA, other.Workbench);
        Assert.Equal(["a.md"], other.Workbench.TabNames);
        Close(appSession);
    }

    [AvaloniaFact(DisplayName = "A file deleted since is said so in the dialog for a failed open, and taken off the list")]
    public async Task MissingFileForgotten()
    {
        var gone = _temp.File("gone.md", "gone");
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        appSession.Settings.RecentDocuments = [new RecentDocument { Path = gone }];
        File.Delete(gone);

        var opening = appSession.OpenRecentAsync(appSession.Settings.RecentDocuments[0], window.Workbench);
        var dialog = await Dialogs.NextAsync(window);
        Assert.Equal(Loc.T(nameof(Strings.Dialog_CannotOpenTitle)), dialog.Title);
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_OK)));
        await opening;

        Assert.Empty(appSession.Settings.RecentDocuments);
        Assert.False(RecentMenu(window).IsEnabled);
        Assert.True(window.Workbench.ActiveDocument.IsBlank);
        Close(appSession);
    }

    [AvaloniaFact(DisplayName = "A document with a front matter title is listed by its title, which a save that changes it updates")]
    public async Task ListedByTitle()
    {
        var post = _temp.File("index.md", "---\ntitle: First title\n---\n\nBody\n");
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.Workbench.SetMode(DocumentMode.Edit);
        await appSession.OpenFileAsync(post, window.Workbench);

        Assert.Equal("First title", ((NativeMenuItem)RecentMenu(window).Menu!.Items[0]).Header);
        Assert.Equal(Path.GetFullPath(post), ((NativeMenuItem)RecentMenu(window).Menu!.Items[0]).ToolTip);

        window.Workbench.ActiveDocument.Editor.Markdown = "---\ntitle: Second title\n---\n\nBody\n";
        Assert.Equal("First title", ((NativeMenuItem)RecentMenu(window).Menu!.Items[0]).Header);
        Assert.True(await window.Workbench.ActiveDocument.SaveAsync());

        Assert.Equal("Second title", ((NativeMenuItem)RecentMenu(window).Menu!.Items[0]).Header);
        Assert.Equal("Second title", Assert.Single(appSession.Settings.RecentDocuments).Title);
        Close(appSession);
    }

    private static NativeMenuItem RecentMenu(DocumentWindow window)
    {
        var file = NativeMenu.GetMenu(window)!.Items.OfType<NativeMenuItem>().First().Menu!;
        return file.Items.OfType<NativeMenuItem>().Single(i => i.Header == Loc.T(nameof(Strings.MenuItem_OpenRecent)));
    }

    private static void Close(AppSession appSession)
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
