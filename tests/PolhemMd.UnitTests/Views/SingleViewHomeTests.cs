using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

/// <summary>The single-view UI's Home and workspace pages: what was opened lately, and a workspace one folder per page.</summary>
public sealed class SingleViewHomeTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "Home says nothing was opened yet until something was, then lists the workspaces and the files")]
    public void RecentLists()
    {
        var (window, main, _) = Show();
        Assert.True(main.Home.ShowsEmpty);
        window.Close();

        var notes = Folder("notes");
        (window, main, _) = Show(appSession =>
        {
            appSession.Settings.RecentWorkspaces.Add(new SavedWorkspace { Folder = notes });
            appSession.Settings.RecentWorkspaces.Add(new SavedWorkspace { Owner = "octo", Repository = "docs", Branch = "main", OnDefaultBranch = true });
            appSession.Settings.RecentDocuments.Add(new RecentDocument { Path = Path.Combine(notes, "todo.md") });
        });

        Assert.False(main.Home.ShowsEmpty);
        Assert.Equal(["notes", "docs"], main.Home.WorkspaceRows.Select(r => AutomationProperties.GetName(r)));
        Assert.Equal(["todo.md"], main.Home.FileRows.Select(r => AutomationProperties.GetName(r)));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A recent folder opens one folder per page: subfolders first, each on a page of its own, and back returns")]
    public async Task FolderByFolder()
    {
        var notes = Folder("notes");
        File.WriteAllText(Path.Combine(notes, "readme.md"), "# Notes");
        Directory.CreateDirectory(Path.Combine(notes, "guides"));
        File.WriteAllText(Path.Combine(notes, "guides", "setup.md"), "# Setup");
        var (window, main, appSession) = Show(a => a.Settings.RecentWorkspaces.Add(new SavedWorkspace { Folder = notes }));

        Dialogs.Click(main.Home.WorkspaceRows[0]);
        await MainViewTests.SettledAsync(main);
        var top = Assert.IsType<WorkspacePage>(main.Pages.CurrentPage);
        Assert.Equal("notes", ((TextBlock)top.Header!).Text);
        Assert.Equal(["guides", "readme.md"], top.Rows.Select(r => AutomationProperties.GetName(r)));

        Dialogs.Click(top.Rows[0]);
        await MainViewTests.SettledAsync(main);
        var guides = Assert.IsType<WorkspacePage>(main.Pages.CurrentPage);
        Assert.Equal("guides", ((TextBlock)guides.Header!).Text);
        Assert.Equal(["setup.md"], guides.Rows.Select(r => AutomationProperties.GetName(r)));

        await main.Pages.PopAsync();
        await MainViewTests.SettledAsync(main);
        Assert.Same(top, main.Pages.CurrentPage);
        Assert.Equal(notes, Assert.Single(appSession.Settings.RecentWorkspaces).Folder);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Search on a workspace page finds the files under it by name, with the folder each is in")]
    public async Task SearchByName()
    {
        var notes = Folder("notes");
        File.WriteAllText(Path.Combine(notes, "readme.md"), "# Notes");
        Directory.CreateDirectory(Path.Combine(notes, "guides", "mac"));
        File.WriteAllText(Path.Combine(notes, "guides", "mac", "Setup.md"), "# Setup");
        var (window, main, _) = Show();
        await main.ShowFolderAsync(notes);
        await MainViewTests.SettledAsync(main);
        var page = Assert.IsType<WorkspacePage>(main.Pages.CurrentPage);

        page.SearchButton.IsChecked = true;
        Assert.True(page.SearchBox.IsVisible);
        page.SearchBox.Text = "setup";
        Dispatcher.UIThread.RunJobs();
        var found = Assert.Single(page.Rows);
        Assert.Equal("Setup.md", AutomationProperties.GetName(found));
        Assert.Contains(Dialogs.All<TextBlock>(found), t => t.Text == "guides/mac");

        page.SearchBox.Text = "nothing";
        Dispatcher.UIThread.RunJobs();
        Assert.Empty(page.Rows);
        Assert.Equal("No results", page.EmptyText);

        page.SearchButton.IsChecked = false;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(["guides", "readme.md"], page.Rows.Select(r => AutomationProperties.GetName(r)));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A recent folder that is gone is said so and taken off Home")]
    public async Task GoneFolder()
    {
        var gone = Path.Combine(_temp.Path, "gone");
        var (window, main, appSession) = Show(a => a.Settings.RecentWorkspaces.Add(new SavedWorkspace { Folder = gone }));

        Dialogs.Click(main.Home.WorkspaceRows[0]);
        Dispatcher.UIThread.RunJobs();

        Assert.True(main.Overlay.IsShowing);
        Assert.Contains(Dialogs.All<TextBlock>(main.Overlay), t => t.Text?.Contains(gone, StringComparison.Ordinal) == true);
        Assert.Empty(appSession.Settings.RecentWorkspaces);
        Assert.True(main.Home.ShowsEmpty);
        Dialogs.Click(Dialogs.All<Button>(main.Overlay).Single(b => b.IsDefault));
        await MainViewTests.SettledAsync(main);
        Assert.Same(main.Home, main.Pages.CurrentPage);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Opening a repository before GitHub is connected points to the Connections settings")]
    public async Task RepositoryNeedsGitHub()
    {
        var (window, main, _) = Show();
        main.Home.OpenRepositoryItem.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
        await MainViewTests.SettledAsync(main);
        var repositories = Assert.IsType<RepositoryPage>(main.Pages.CurrentPage);
        await repositories.Loading;
        Assert.True(repositories.ShowsNotConnected);

        Dialogs.Click(repositories.ConnectButton);
        await MainViewTests.SettledAsync(main);
        Assert.Equal(SettingsPage.Connections, Assert.IsType<SettingsKindPage>(main.Pages.CurrentPage).Kind);
        window.Close();
    }

    private string Folder(string name)
    {
        var folder = Path.Combine(_temp.Path, name);
        Directory.CreateDirectory(folder);
        return folder;
    }

    private (Window Window, MainView Main, AppSession AppSession) Show(Action<AppSession>? setUp = null)
    {
        var appSession = new AppSession(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        setUp?.Invoke(appSession);
        var main = new MainView(appSession);
        var window = new Window { Width = 390, Height = 844, Content = main };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, main, appSession);
    }
}
