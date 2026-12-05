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
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();
        window.SetMode(DocumentMode.Edit);

        await workspace.OpenFileAsync(a, window);
        await window.OpenFileHereAsync(b, preview: false);
        await workspace.OpenAddressAsync(new Uri(Page), window);
        window.NewTab().Editor.Markdown = "never saved";

        Assert.Equal([Page, Path.GetFullPath(b), Path.GetFullPath(a)], workspace.Settings.RecentDocuments.Select(RecentDocumentList.FullName));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Save As lists the document under its new name")]
    public async Task SaveAsLists()
    {
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();
        window.ActiveDocument.Editor.Markdown = "new";
        var path = Path.Combine(_temp.Path, "saved.md");

        Assert.True(await window.ActiveDocument.SaveAsAsync(path));

        Assert.Equal(Path.GetFullPath(path), Assert.Single(workspace.Settings.RecentDocuments).Path);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The tabs of the last run opening again leave the list as it was")]
    public async Task RestoreLeavesList()
    {
        var (a, b) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"));
        var workspace = NewWorkspace();
        workspace.Settings.RecentDocuments = [new RecentDocument { Path = a }, new RecentDocument { Path = b }];
        workspace.Settings.OpenWindows = [new SavedWindow { Mode = DocumentMode.Edit, Tabs = [new SavedTab { Path = b }, new SavedTab { Path = a }] }];

        await workspace.RestoreWindowsAsync();

        Assert.Equal([a, b], workspace.Settings.RecentDocuments.Select(d => d.Path));
        Close(workspace);
    }

    [AvaloniaFact(DisplayName = "Every window's Open Recent follows a document opened in any of them, and Clear Menu empties and disables it")]
    public async Task MenuInEveryWindow()
    {
        var a = _temp.File("a.md", "a");
        var workspace = NewWorkspace();
        var first = workspace.NewWindow();
        var second = workspace.NewWindow();
        Assert.False(RecentMenu(first).IsEnabled);

        await workspace.OpenFileAsync(a, second);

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

        Assert.Empty(workspace.Settings.RecentDocuments);
        Assert.False(RecentMenu(second).IsEnabled);
        Close(workspace);
    }

    [AvaloniaFact(DisplayName = "Choosing a document opens it in the empty tab shown, or shows the tab that has it open")]
    public async Task OpensOrShows()
    {
        var (a, b) = (_temp.File("a.md", "a"), _temp.File("b.md", "b"));
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();
        window.SetMode(DocumentMode.Edit);
        await workspace.OpenFileAsync(a, window);
        await workspace.OpenFileAsync(b, window);
        window.ShowTab(window.Tabs[1]);
        var recentA = workspace.Settings.RecentDocuments.Single(d => d.Path == Path.GetFullPath(a));

        await workspace.OpenRecentAsync(recentA, window);
        Assert.Same(window.Tabs[0], window.ActiveDocument);

        var other = workspace.NewWindow();
        await window.CloseTabAsync(window.Tabs[0]);
        await workspace.OpenRecentAsync(recentA, other);
        Assert.Equal(["a.md"], other.TabNames);
        Close(workspace);
    }

    [AvaloniaFact(DisplayName = "A file deleted since is said so in the dialog for a failed open, and taken off the list")]
    public async Task MissingFileForgotten()
    {
        var gone = _temp.File("gone.md", "gone");
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();
        workspace.Settings.RecentDocuments = [new RecentDocument { Path = gone }];
        File.Delete(gone);

        var opening = workspace.OpenRecentAsync(workspace.Settings.RecentDocuments[0], window);
        var dialog = await Dialogs.NextAsync(window);
        Assert.Equal(Loc.T(nameof(Strings.Dialog_CannotOpenTitle)), dialog.Title);
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_OK)));
        await opening;

        Assert.Empty(workspace.Settings.RecentDocuments);
        Assert.False(RecentMenu(window).IsEnabled);
        Assert.True(window.ActiveDocument.IsBlank);
        Close(workspace);
    }

    [AvaloniaFact(DisplayName = "A document with a front matter title is listed by its title, which a save that changes it updates")]
    public async Task ListedByTitle()
    {
        var post = _temp.File("index.md", "---\ntitle: First title\n---\n\nBody\n");
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();
        window.SetMode(DocumentMode.Edit);
        await workspace.OpenFileAsync(post, window);

        Assert.Equal("First title", ((NativeMenuItem)RecentMenu(window).Menu!.Items[0]).Header);
        Assert.Equal(Path.GetFullPath(post), ((NativeMenuItem)RecentMenu(window).Menu!.Items[0]).ToolTip);

        window.ActiveDocument.Editor.Markdown = "---\ntitle: Second title\n---\n\nBody\n";
        Assert.Equal("First title", ((NativeMenuItem)RecentMenu(window).Menu!.Items[0]).Header);
        Assert.True(await window.ActiveDocument.SaveAsync());

        Assert.Equal("Second title", ((NativeMenuItem)RecentMenu(window).Menu!.Items[0]).Header);
        Assert.Equal("Second title", Assert.Single(workspace.Settings.RecentDocuments).Title);
        Close(workspace);
    }

    private static NativeMenuItem RecentMenu(DocumentWindow window)
    {
        var file = NativeMenu.GetMenu(window)!.Items.OfType<NativeMenuItem>().First().Menu!;
        return file.Items.OfType<NativeMenuItem>().Single(i => i.Header == Loc.T(nameof(Strings.MenuItem_OpenRecent)));
    }

    private static void Close(Workspace workspace)
    {
        foreach (var window in workspace.Windows.ToList())
        {
            window.Close();
        }
    }

    private Workspace NewWorkspace()
    {
        var workspace = new Workspace(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        workspace.Http = new FakeHttpHandler().Text(Page, "# Notes\n").Client();
        return workspace;
    }
}
