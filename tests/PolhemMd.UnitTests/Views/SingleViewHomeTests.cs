using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.GitHub;
using PolhemMd.GoogleDrive;
using PolhemMd.Localization;
using PolhemMd.UnitTests.GitHub;
using PolhemMd.UnitTests.GoogleDrive;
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

        Dialogs.Click(main.Home.WorkspaceRows.First());
        await MainViewTests.SettledAsync(main);
        var top = Assert.IsType<WorkspacePage>(main.Pages.CurrentPage);
        Assert.Equal("notes", ((TextBlock)top.Header!).Text);
        Assert.Equal(["guides", "readme.md"], top.Rows.Select(r => AutomationProperties.GetName(r)));

        Dialogs.Click(top.Rows.First());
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

        Dialogs.Click(main.Home.WorkspaceRows.First());
        Dispatcher.UIThread.RunJobs();

        Assert.True(main.Overlay.IsShowing);
        Assert.Contains(Dialogs.All<TextBlock>(main.Overlay), t => t.Text == Loc.T(nameof(Strings.Dialog_CannotOpenFolderTitle)));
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

    [AvaloniaFact(DisplayName = "Where GitHub connects with a token, the repository page takes one in place and then lists the repositories it reaches")]
    public async Task RepositoryPageWithToken()
    {
        using var github = new FakeGitHub();
        github.On("GET user", """{"login":"octo"}""")
            .On("GET user/repos?per_page=100&page=1", """[{"name":"notes","owner":{"login":"octo"},"default_branch":"main"}]""");
        var (window, main, _) = Show(a => a.Http = new HttpClient(github, disposeHandler: false), gitHubByToken: true);

        await main.ShowRepositoriesAsync();
        await MainViewTests.SettledAsync(main);
        var repositories = Assert.IsType<RepositoryPage>(main.Pages.CurrentPage);
        await repositories.Loading;
        Assert.True(repositories.ShowsNotConnected);
        var form = Assert.IsType<GitHubTokenForm>(repositories.TokenForm);
        form.Token.Text = "github_pat_x";
        await form.ConnectAsync();
        await repositories.Loading;

        Assert.False(repositories.ShowsNotConnected);
        Assert.Equal(["notes"], repositories.Rows.Select(r => AutomationProperties.GetName(r)));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A repository picked from the list opens in place of the list, at its default branch, and is remembered")]
    public async Task RepositoryPicked()
    {
        using var github = new FakeGitHub();
        github.On("GET user/installations?per_page=100&page=1", """{"installations":[{"id":1}]}""")
            .On("GET user/installations/1/repositories?per_page=100&page=1", """{"repositories":[{"name":"notes","owner":{"login":"octo"},"default_branch":"main"},{"name":"site","owner":{"login":"acme"},"default_branch":"main"}]}""")
            .On("GET repos/octo/notes/branches?per_page=100&page=1", """[{"name":"main"},{"name":"draft"}]""")
            .Head("octo", "notes", "main", "head1")
            .On("GET repos/octo/notes/git/trees/head1?recursive=1", """{"tree":[{"path":"README.md","type":"blob"},{"path":"docs/a.md","type":"blob"}]}""");
        var (window, main, appSession) = Show(a => a.Http = new HttpClient(github, disposeHandler: false));
        await appSession.GitHubSession.SignedInAsync(new GitHubToken("t", null, null, null));

        await main.ShowRepositoriesAsync();
        await MainViewTests.SettledAsync(main);
        var repositories = Assert.IsType<RepositoryPage>(main.Pages.CurrentPage);
        await repositories.Loading;
        Assert.False(repositories.ShowsNotConnected);
        Assert.Equal(["site", "notes"], repositories.Rows.Select(r => AutomationProperties.GetName(r)));
        repositories.Filter.Text = "octo";
        Dispatcher.UIThread.RunJobs();
        Dialogs.Click(Assert.Single(repositories.Rows));
        await MainViewTests.SettledAsync(main);

        var page = Assert.IsType<WorkspacePage>(main.Pages.CurrentPage);
        Assert.Equal("octo/notes", ((TextBlock)page.Header!).Text);
        Assert.Equal(["docs", "README.md"], page.Rows.Select(r => AutomationProperties.GetName(r)));
        var saved = Assert.Single(appSession.Settings.RecentWorkspaces);
        Assert.Equal(("octo/notes", "main"), (saved.FullName, saved.Branch));
        await main.Pages.PopAsync();
        await MainViewTests.SettledAsync(main);
        Assert.Same(main.Home, main.Pages.CurrentPage);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A recent repository GitHub no longer finds is said so and taken off Home")]
    public async Task GoneRepository()
    {
        using var github = new FakeGitHub();
        var (window, main, appSession) = Show(a =>
        {
            a.Http = new HttpClient(github, disposeHandler: false);
            a.Settings.RecentWorkspaces.Add(new SavedWorkspace { Owner = "octo", Repository = "gone", Branch = "main" });
        });
        await appSession.GitHubSession.SignedInAsync(new GitHubToken("t", null, null, null));

        var opening = main.OpenRecentWorkspaceAsync(appSession.Settings.RecentWorkspaces[0]);
        await AnsweredAsync(main);
        await opening;

        Assert.Empty(appSession.Settings.RecentWorkspaces);
        Assert.Same(main.Home, main.Pages.CurrentPage);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A Google Drive folder picked from the + menu opens with what the app may reach of it, and is remembered")]
    public async Task DriveFolderPicked()
    {
        using var drive = new FakeDrive();
        drive.Folder("d1", "Notes")
            .Children("d1", FakeDrive.Item("f1", "notes.md", parent: "d1"), FakeDrive.Item("s1", "sub", DriveApp.FolderMimeType, null, "d1"))
            .Children("s1", FakeDrive.Item("f3", "deep.md", parent: "s1"));
        var signIn = new FakeDriveSignIn { Authorize = (_, _) => Task.FromResult(FakeDriveSignIn.Authorized("d1")) };
        var (window, main, appSession) = Show(a => UseDrive(a, drive, signIn));

        await main.OpenDriveFolderAsync();
        await MainViewTests.SettledAsync(main);

        var page = Assert.IsType<WorkspacePage>(main.Pages.CurrentPage);
        Assert.Equal("Notes", ((TextBlock)page.Header!).Text);
        Assert.Equal(["sub", "notes.md"], page.Rows.Select(r => AutomationProperties.GetName(r)));
        Assert.Equal("d1", Assert.Single(appSession.Settings.RecentWorkspaces).DriveFolderId);

        Dialogs.Click(page.Rows.Last());
        await MainViewTests.SettledAsync(main);
        Assert.Equal("notes.md", Assert.IsType<DocumentPage>(main.Pages.CurrentPage).Title);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A recent Google Drive folder that Drive no longer has is said so and taken off Home")]
    public async Task GoneDriveFolder()
    {
        using var drive = new FakeDrive();
        var (window, main, appSession) = Show(a =>
        {
            UseDrive(a, drive, new FakeDriveSignIn());
            a.Settings.RecentWorkspaces.Add(new SavedWorkspace { DriveFolderId = "gone", DriveFolderName = "Old" });
        });

        var opening = main.OpenRecentWorkspaceAsync(appSession.Settings.RecentWorkspaces[0]);
        await AnsweredAsync(main);
        await opening;
        Assert.Empty(appSession.Settings.RecentWorkspaces);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Home shows where each recent file is: its folder, its repository, Google Drive or its site")]
    public async Task RecentFilePlaces()
    {
        var notes = Folder("notes");
        var (window, main, _) = Show(a => a.Settings.RecentDocuments.AddRange(
        [
            new RecentDocument { Path = Path.Combine(notes, "todo.md") },
            new RecentDocument { GitHubOwner = "octo", GitHubRepository = "docs", GitHubBranch = "main", GitHubPath = "guide.md", OnDefaultBranch = true },
            new RecentDocument { DriveFileId = "f1", DriveFileName = "plan.md" },
            new RecentDocument { Address = new Uri("https://example.com/readme.md") },
        ]));

        var rows = main.Home.FileRows.ToList();
        Assert.Equal(4, rows.Count);
        Assert.Equal(
            ["notes", "octo/docs", "Google Drive", "example.com"],
            rows.Select(r => Dialogs.All<TextBlock>(r).ElementAt(1).Text));

        Dialogs.Click(rows[0]);
        await MainViewTests.SettledAsync(main);
        Assert.Equal("todo.md", Assert.IsType<DocumentPage>(main.Pages.CurrentPage).Title);
        window.Close();
    }

    private string Folder(string name)
    {
        var folder = Path.Combine(_temp.Path, name);
        Directory.CreateDirectory(folder);
        return folder;
    }

    /// <summary>Waits for the message the view shows, and closes it with its last button.</summary>
    private static async Task AnsweredAsync(MainView main)
    {
        for (var i = 0; i < 200 && !main.Overlay.IsShowing; i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
        Assert.True(main.Overlay.IsShowing);
        Dialogs.Click(Dialogs.All<Button>(main.Overlay).Last());
        Dispatcher.UIThread.RunJobs();
    }

    private static void UseDrive(AppSession appSession, FakeDrive drive, FakeDriveSignIn signIn)
    {
        var credentials = Task.FromResult<ICredentialStore>(FakeDrive.ConnectedStore());
        appSession.Http = new HttpClient(drive, disposeHandler: false);
        appSession.DriveSession = new DriveSession(credentials, signIn, TimeProvider.System);
    }

    private (Window Window, MainView Main, AppSession AppSession) Show(Action<AppSession>? setUp = null, bool gitHubByToken = false)
    {
        var appSession = new AppSession(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()))
        {
            GitHubByToken = gitHubByToken,
            // No test reaches the web.
            Http = new FakeHttpHandler().Client(),
        };
        setUp?.Invoke(appSession);
        var main = new MainView(appSession);
        var window = new Window { Width = 390, Height = 844, Content = main };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, main, appSession);
    }
}
