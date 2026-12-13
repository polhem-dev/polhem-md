using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.Folders;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.UnitTests.Folders;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

/// <summary>
/// Folders the system hands over without a path, as Android's Storage Access Framework does: listed, opened and opened
/// again through the system rather than by path.
/// </summary>
public sealed class SingleViewStoredFolderTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "A folder handed over without a path opens as a workspace, its files open, and it is remembered by its bookmark")]
    public async Task Opens()
    {
        var (window, main, appSession) = Show();
        var folder = new MemoryStoredFolder("notes", "content://notes", "bookmark:notes").File("alpha.md").File("pic.png");
        folder.Folder("sub").File("beta.md");

        Assert.True(await main.ShowStoredFolderAsync(folder));
        await MainViewTests.SettledAsync(main);

        var page = Assert.IsType<WorkspacePage>(main.Pages.CurrentPage);
        Assert.Equal("notes", ((TextBlock)page.Header!).Text);
        Assert.Equal(["sub", "alpha.md"], page.Rows.Select(r => AutomationProperties.GetName(r)));
        var saved = Assert.Single(appSession.Settings.RecentWorkspaces);
        Assert.Equal(("bookmark:notes", "notes"), (saved.StoredFolderBookmark, saved.StoredFolderName));

        Dialogs.Click(page.Rows.Last());
        for (var i = 0; i < 400 && main.Pages.CurrentPage is not DocumentPage; i++)
        {
            await MainViewTests.SettledAsync(main);
        }
        Assert.False(main.Overlay.IsShowing, string.Join(" | ", Dialogs.All<TextBlock>(main.Overlay).Select(t => t.Text)));
        Assert.Equal("alpha.md", Assert.IsType<DocumentPage>(main.Pages.CurrentPage).Title);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A folder the system no longer lets the app read says so and opens nothing")]
    public async Task Unreadable()
    {
        var (window, main, appSession) = Show();
        var folder = new MemoryStoredFolder("notes", "content://notes", "bookmark:notes") { Fails = true };

        var opening = main.ShowStoredFolderAsync(folder);
        await AnsweredAsync(main, Loc.T(nameof(Strings.Dialog_CannotOpenFolderTitle)));

        Assert.False(await opening);
        Assert.Same(main.Home, main.Pages.CurrentPage);
        Assert.Empty(appSession.Settings.RecentWorkspaces);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A picked folder is listed through its storage item, and the recent list opens it again until it is gone")]
    public async Task StorageItem()
    {
        var notes = Path.Combine(_temp.Path, "notes");
        Directory.CreateDirectory(Path.Combine(notes, "sub"));
        File.WriteAllText(Path.Combine(notes, "alpha.md"), "# Alpha\n");
        File.WriteAllText(Path.Combine(notes, "sub", "beta.md"), "# Beta\n");
        var (window, main, appSession) = Show();
        var picked = await window.StorageProvider.TryGetFolderFromPathAsync(new Uri(notes + Path.DirectorySeparatorChar));

        var folder = await StorageItemFolder.CreateAsync(picked!);
        Assert.Equal("notes", folder.Name);
        Assert.NotNull(folder.Bookmark);
        var items = await folder.ListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(["sub"], items.Folders.Select(f => f.Name));
        Assert.Equal(["alpha.md"], items.Files.Select(f => f.Name));
        Assert.Null(items.Folders[0].Bookmark);

        Assert.True(await main.ShowStoredFolderAsync(folder));
        await MainViewTests.SettledAsync(main);
        await main.Pages.PopAsync();
        await MainViewTests.SettledAsync(main);

        await main.OpenRecentWorkspaceAsync(appSession.Settings.RecentWorkspaces[0]);
        await MainViewTests.SettledAsync(main);
        var page = Assert.IsType<WorkspacePage>(main.Pages.CurrentPage);
        Assert.Equal(["sub", "alpha.md"], page.Rows.Select(r => AutomationProperties.GetName(r)));
        await main.Pages.PopAsync();
        await MainViewTests.SettledAsync(main);

        Directory.Delete(notes, recursive: true);
        var opening = main.OpenRecentWorkspaceAsync(appSession.Settings.RecentWorkspaces[0]);
        await AnsweredAsync(main, Loc.T(nameof(Strings.Dialog_CannotOpenFolderTitle)), Loc.F(nameof(Strings.Workspace_StoredFolderGone), "notes"));
        await opening;
        Assert.Empty(appSession.Settings.RecentWorkspaces);
        window.Close();
    }

    private static async Task AnsweredAsync(MainView main, params string[] texts)
    {
        for (var i = 0; i < 200 && !main.Overlay.IsShowing; i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
        Assert.True(main.Overlay.IsShowing);
        foreach (var text in texts)
        {
            Assert.Contains(Dialogs.All<TextBlock>(main.Overlay), t => t.Text == text);
        }
        Dialogs.Click(Dialogs.All<Button>(main.Overlay).Last());
        Dispatcher.UIThread.RunJobs();
    }

    private (Window Window, MainView Main, AppSession AppSession) Show()
    {
        var appSession = new AppSession(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()))
        {
            // No test reaches the web.
            Http = new FakeHttpHandler().Client(),
        };
        var main = new MainView(appSession);
        var window = new Window { Width = 390, Height = 844, Content = main };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, main, appSession);
    }
}
