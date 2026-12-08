using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.GitHub;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.UnitTests.GitHub;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class ConnectionSettingsPageTests : IDisposable
{
    private const string DeviceCode = """{"device_code":"d","user_code":"ABCD-1234","verification_uri":"https://github.com/login/device","interval":5,"expires_in":900}""";

    private readonly TempDirectory _temp = new();
    private readonly FakeGitHub _github = new();
    private Func<TimeSpan, CancellationToken, Task> _delay = (_, _) => Task.CompletedTask;
    private SettingsWindow? _window;

    public void Dispose()
    {
        _window?.Close();
        _github.Dispose();
        _temp.Dispose();
    }

    [AvaloniaFact(DisplayName = "Not connected, the GitHub card offers to connect; connected with GitHub's code, it names the account and where the app is installed")]
    public async Task Connects()
    {
        _github.On("POST login/device/code", DeviceCode)
            .On("POST login/oauth/access_token", """{"access_token":"a","expires_in":28800,"refresh_token":"r","refresh_token_expires_in":15724800}""");
        Connected();
        var (appSession, page) = Open();

        await page.ActivateAsync();
        Assert.True(page.ShowsConnect);

        await page.SignInAsync();
        await UntilAsync(() => page.Installations.Any());

        Assert.True(await appSession.GitHubSession.IsSignedInAsync());
        Assert.True(page.ShowsConnected);
        Assert.Equal(Loc.F(nameof(Strings.GitHub_Connected), "octo"), page.Account);
        Assert.Equal(
            [new GitHubInstallation("octo", false, true), new GitHubInstallation("polhem-dev", true, false)],
            page.Installations);
    }

    [AvaloniaFact(DisplayName = "The card shows GitHub's code while waiting for it to be entered, and Cancel stops connecting")]
    public async Task CancelsConnecting()
    {
        _github.On("POST login/device/code", DeviceCode).On("POST login/oauth/access_token", """{"error":"authorization_pending"}""");
        _delay = (_, cancellationToken) => Task.Delay(Timeout.Infinite, cancellationToken);
        var (appSession, page) = Open();

        var signingIn = page.SignInAsync();
        await UntilAsync(() => page.Code == "ABCD-1234");
        // The Google Drive card below has buttons of the same names, hidden while it is not connecting or connected.
        Dialogs.Click(Dialogs.All<Button>(page).Single(b => b.IsEffectivelyVisible && b.Content as string == Loc.T(nameof(Strings.Action_Cancel))));
        await signingIn;

        Assert.Null(page.Code);
        Assert.Null(page.Error);
        Assert.False(await appSession.GitHubSession.IsSignedInAsync());
    }

    [AvaloniaFact(DisplayName = "A connection the user declined says why on the card")]
    public async Task Declined()
    {
        _github.On("POST login/device/code", DeviceCode)
            .On("POST login/oauth/access_token", """{"error":"access_denied","error_description":"The user declined."}""");
        var (_, page) = Open();

        await page.SignInAsync();

        Assert.Equal(Loc.F(nameof(Strings.GitHub_SignInFailed), "The user declined."), page.Error);
    }

    [AvaloniaFact(DisplayName = "Disconnect forgets the sign-in, offers GitHub's settings to revoke the app, and the card offers to connect again")]
    public async Task Disconnects()
    {
        Connected();
        var (appSession, page) = Open();
        await appSession.GitHubSession.SignedInAsync(new GitHubToken("t", null, null, null));
        await UntilAsync(() => page.Installations.Any());

        Dialogs.Click(Dialogs.All<Button>(page).Single(b => b.IsEffectivelyVisible && b.Content as string == Loc.T(nameof(Strings.GitHub_Disconnect))));
        var message = await Dialogs.NextAsync(_window!);
        await Dialogs.ClickAsync(_window!, message, Loc.T(nameof(Strings.Action_OK)));

        Assert.False(await appSession.GitHubSession.IsSignedInAsync());
        await UntilAsync(() => page.ShowsConnect);
    }

    [AvaloniaFact(DisplayName = "The card says when the app is installed nowhere yet")]
    public async Task NotInstalled()
    {
        _github.On("GET user", """{"login":"octo"}""").On("GET user/installations?per_page=100&page=1", """{"installations":[]}""");
        var (appSession, page) = Open();
        await appSession.GitHubSession.SignedInAsync(new GitHubToken("t", null, null, null));

        await UntilAsync(() => page.Account == Loc.F(nameof(Strings.GitHub_Connected), "octo"));
        Assert.Empty(page.Installations);
    }

    private void Connected() =>
        _github.On("GET user", """{"login":"octo"}""")
            .On("GET user/installations?per_page=100&page=1", """{"installations":[{"id":2,"account":{"login":"polhem-dev","type":"Organization"},"repository_selection":"selected"},{"id":1,"account":{"login":"octo","type":"User"},"repository_selection":"all"}]}""");

    private (AppSession AppSession, ConnectionSettingsPage Page) Open()
    {
        var http = new HttpClient(_github, disposeHandler: false);
        var credentials = Task.FromResult<ICredentialStore>(new InMemoryCredentialStore());
        var appSession = new AppSession(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), credentials) { Http = http };
        appSession.GitHubSession = new GitHubSession(credentials, new GitHubSignIn(http, TimeProvider.System, (wait, token) => _delay(wait, token)), TimeProvider.System);
        _window = new SettingsWindow(appSession);
        _window.Show();
        _window.SelectPage(SettingsPage.Connections);
        Dispatcher.UIThread.RunJobs();
        return (appSession, _window.Connections);
    }

    private static async Task UntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 400 && !condition(); i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(5);
        }
        Assert.True(condition());
    }
}
