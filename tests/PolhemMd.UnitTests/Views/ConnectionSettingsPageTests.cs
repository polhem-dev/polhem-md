using System.Net;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.GitHub;
using PolhemMd.GoogleDrive;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.UnitTests.GitHub;
using PolhemMd.UnitTests.GoogleDrive;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class ConnectionSettingsPageTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly FakeDrive _drive = new();
    private readonly FakeDriveSignIn _signIn = new();
    private SettingsWindow? _window;
    private AppSession? _appSession;

    public void Dispose()
    {
        _window?.Close();
        _drive.Dispose();
        _temp.Dispose();
    }

    [AvaloniaFact(DisplayName = "The page lists each service with its status, and no card until a row is clicked")]
    public async Task ListsServices()
    {
        var page = Open(FakeDrive.ConnectedStore());

        await page.ActivateAsync();

        Assert.Null(page.Opened);
        Assert.True(page.RowOf(page.GitHub).IsEffectivelyVisible);
        Assert.False(OnScreen(page.GitHub));
        Assert.Equal(Loc.T(nameof(Strings.Connections_NotConnected)), page.StatusOf(page.GitHub));
        Assert.Equal(Loc.F(nameof(Strings.Drive_Connected), "octo@example.com"), page.StatusOf(page.Drive));
        Assert.Equal("Google Drive", AutomationProperties.GetName(page.RowOf(page.Drive)));
        Assert.Equal(page.StatusOf(page.Drive), AutomationProperties.GetHelpText(page.RowOf(page.Drive)));
    }

    [AvaloniaFact(DisplayName = "A connected GitHub account is named in its row, as the Google Drive account is")]
    public async Task NamesTheGitHubAccount()
    {
        var store = FakeDrive.ConnectedStore();
        store.Set(GitHubApp.CredentialAccount, new GitHubToken("t", null, null, null).Serialize());
        var page = Open(store, GitHubAnswers(new FakeGitHub()));

        await page.ActivateAsync();

        Assert.Equal(Loc.F(nameof(Strings.GitHub_Connected), "octo"), page.StatusOf(page.GitHub));
        Assert.Equal(page.StatusOf(page.GitHub), AutomationProperties.GetHelpText(page.RowOf(page.GitHub)));
    }

    [AvaloniaFact(DisplayName = "The GitHub row names the account even when GitHub does not list where the app is installed")]
    public async Task NamesTheGitHubAccountWithoutInstallations()
    {
        var store = new InMemoryCredentialStore();
        store.Set(GitHubApp.CredentialAccount, new GitHubToken("t", null, null, null).Serialize());
        var github = new FakeGitHub()
            .On("GET user", """{"login":"octo"}""")
            .On("GET user/installations?per_page=100&page=1", HttpStatusCode.InternalServerError, """{"message":"Server Error"}""");
        var page = Open(store, github);

        await page.ActivateAsync();

        Assert.Equal(Loc.F(nameof(Strings.GitHub_Connected), "octo"), page.StatusOf(page.GitHub));
        Assert.Equal(Loc.F(nameof(Strings.GitHub_Connected), "octo"), page.GitHub.Account);
    }

    [AvaloniaFact(DisplayName = "A GitHub account connected while the list shows is named in its row once GitHub says who it is")]
    public async Task NamesTheGitHubAccountWhenItArrives()
    {
        var page = Open(new InMemoryCredentialStore(), GitHubAnswers(new FakeGitHub()));
        await page.ActivateAsync();
        Assert.Equal(Loc.T(nameof(Strings.Connections_NotConnected)), page.StatusOf(page.GitHub));

        await ((GitHubSession)_appSession!.GitHubSession).SignedInAsync(new GitHubToken("t", null, null, null));

        await UntilAsync(() => page.StatusOf(page.GitHub) == Loc.F(nameof(Strings.GitHub_Connected), "octo"));
    }

    [AvaloniaFact(DisplayName = "A row opens its service's card, and the back button returns to the list")]
    public async Task OpensAndGoesBack()
    {
        var page = Open(new InMemoryCredentialStore());
        await page.ActivateAsync();

        Dialogs.Click(page.RowOf(page.Drive));
        _window!.UpdateLayout();

        Assert.Same(page.Drive, page.Opened);
        Assert.True(OnScreen(page.Drive));
        Assert.False(page.RowOf(page.Drive).IsEffectivelyVisible);

        Dialogs.Click(Dialogs.All<Button>(page).Single(b => b.IsEffectivelyVisible && AutomationProperties.GetName(b) == Loc.T(nameof(Strings.Connections_Back))));
        _window.UpdateLayout();

        Assert.Null(page.Opened);
        Assert.True(page.RowOf(page.Drive).IsEffectivelyVisible);
        Assert.False(OnScreen(page.Drive));
    }

    [AvaloniaFact(DisplayName = "Connecting on a card shows in the list on the way back")]
    public async Task StatusFollowsTheCard()
    {
        _signIn.Authorize = (_, _) => Task.FromResult(FakeDriveSignIn.Authorized());
        _drive.Account("octo@example.com");
        var page = Open(new InMemoryCredentialStore());
        await page.ActivateAsync();
        Assert.Equal(Loc.T(nameof(Strings.Connections_NotConnected)), page.StatusOf(page.Drive));

        page.Open(page.Drive);
        await page.Drive.ConnectAsync();
        page.ShowList();

        await UntilAsync(() => page.StatusOf(page.Drive) == Loc.F(nameof(Strings.Drive_Connected), "octo@example.com"));
    }

    [AvaloniaFact(DisplayName = "A connection that stopped working says so in the list")]
    public async Task ReconnectNeeded()
    {
        var store = new InMemoryCredentialStore();
        store.Set(DriveApp.CredentialAccount, new DriveToken(string.Empty, null, null, null, "octo@example.com").Serialize());
        var page = Open(store);

        await page.ActivateAsync();

        Assert.Equal(Loc.T(nameof(Strings.Connections_ReconnectNeeded)), page.StatusOf(page.Drive));
    }

    [AvaloniaFact(DisplayName = "Asked for a service, the page opens straight at its card")]
    public void OpensAService()
    {
        var page = Open(new InMemoryCredentialStore());

        page.Open(ConnectionService.GitHub);
        _window!.UpdateLayout();

        Assert.Same(page.GitHub, page.Opened);
        Assert.True(OnScreen(page.GitHub));
    }

    // GitHub's answers, for a test that connects GitHub; the Google Drive account comes from the store either way.
    private static FakeGitHub GitHubAnswers(FakeGitHub github) =>
        github.On("GET user", """{"login":"octo"}""")
            .On("GET user/installations?per_page=100&page=1", """{"installations":[{"id":1,"account":{"login":"octo","type":"User"},"repository_selection":"all"}]}""");

    private ConnectionSettingsPage Open(InMemoryCredentialStore store, HttpMessageHandler? http = null)
    {
        var credentials = Task.FromResult<ICredentialStore>(store);
        var client = new HttpClient(http ?? _drive, disposeHandler: http is not null);
        var appSession = new AppSession(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), credentials) { Http = client };
        appSession.DriveSession = new DriveSession(credentials, _signIn, TimeProvider.System);
        appSession.GitHubSession = new GitHubSession(credentials, new GitHubSignIn(client, TimeProvider.System), TimeProvider.System);
        _appSession = appSession;
        _window = new SettingsWindow(appSession);
        _window.Show();
        _window.Sheet.SelectPage(SettingsPage.Connections);
        Dispatcher.UIThread.RunJobs();
        return _window.Sheet.Connections;
    }

    // A card not opened yet is in no window, where it counts as visible.
    private static bool OnScreen(Control control) => control.IsEffectivelyVisible && TopLevel.GetTopLevel(control) is not null;

    private static async Task UntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 400 && !condition(); i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
        Assert.True(condition());
    }
}
