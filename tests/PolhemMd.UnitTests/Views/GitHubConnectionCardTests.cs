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

public sealed class GitHubConnectionCardTests : IDisposable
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
        var (appSession, card) = Open();

        await card.ActivateAsync();
        Assert.True(card.ShowsConnect);

        await card.SignInAsync();
        await UntilAsync(() => card.Installations.Any());

        Assert.True(await appSession.GitHubSession.IsSignedInAsync());
        Assert.True(card.ShowsConnected);
        Assert.Equal(Loc.F(nameof(Strings.GitHub_Connected), "octo"), card.Account);
        Assert.Equal(
            [new GitHubInstallation("octo", false, true), new GitHubInstallation("polhem-dev", true, false)],
            card.Installations);
    }

    [AvaloniaFact(DisplayName = "The card shows GitHub's code while waiting for it to be entered, and Cancel stops connecting")]
    public async Task CancelsConnecting()
    {
        _github.On("POST login/device/code", DeviceCode).On("POST login/oauth/access_token", """{"error":"authorization_pending"}""");
        _delay = (_, cancellationToken) => Task.Delay(Timeout.Infinite, cancellationToken);
        var (appSession, card) = Open();

        var signingIn = card.SignInAsync();
        await UntilAsync(() => card.Code == "ABCD-1234");
        // The Google Drive card, not open, has buttons of the same names.
        Dialogs.Click(Dialogs.All<Button>(card).Single(b => b.IsEffectivelyVisible && b.Content as string == Loc.T(nameof(Strings.Action_Cancel))));
        await signingIn;

        Assert.Null(card.Code);
        Assert.Null(card.Error);
        Assert.False(await appSession.GitHubSession.IsSignedInAsync());
    }

    [AvaloniaFact(DisplayName = "A connection the user declined says why on the card")]
    public async Task Declined()
    {
        _github.On("POST login/device/code", DeviceCode)
            .On("POST login/oauth/access_token", """{"error":"access_denied","error_description":"The user declined."}""");
        var (_, card) = Open();

        await card.SignInAsync();

        Assert.Equal(Loc.F(nameof(Strings.GitHub_SignInFailed), "The user declined."), card.Error);
    }

    [AvaloniaFact(DisplayName = "Disconnect forgets the sign-in, offers GitHub's settings to revoke the app, and the card offers to connect again")]
    public async Task Disconnects()
    {
        Connected();
        var (appSession, card) = Open();
        await appSession.GitHubSession.SignedInAsync(new GitHubToken("t", null, null, null));
        await UntilAsync(() => card.Installations.Any());

        Dialogs.Click(Dialogs.All<Button>(card).Single(b => b.IsEffectivelyVisible && b.Content as string == Loc.T(nameof(Strings.GitHub_Disconnect))));
        var message = await Dialogs.NextAsync(_window!);
        await Dialogs.ClickAsync(_window!, message, Loc.T(nameof(Strings.Action_OK)));

        Assert.False(await appSession.GitHubSession.IsSignedInAsync());
        await UntilAsync(() => card.ShowsConnect);
    }

    [AvaloniaFact(DisplayName = "The card says when the app is installed nowhere yet")]
    public async Task NotInstalled()
    {
        _github.On("GET user", """{"login":"octo"}""").On("GET user/installations?per_page=100&page=1", """{"installations":[]}""");
        var (appSession, card) = Open();
        await appSession.GitHubSession.SignedInAsync(new GitHubToken("t", null, null, null));

        await UntilAsync(() => card.Account == Loc.F(nameof(Strings.GitHub_Connected), "octo"));
        Assert.Empty(card.Installations);
    }

    [AvaloniaFact(DisplayName = "Where GitHub connects with a token, the card takes one, says when GitHub refuses it, and lists no installations once connected")]
    public async Task ConnectsWithToken()
    {
        _github.On("GET user", System.Net.HttpStatusCode.Unauthorized, """{"message":"Bad credentials"}""").On("GET user", """{"login":"octo"}""");
        var (appSession, card) = Open(byToken: true);
        await card.ActivateAsync();
        Assert.True(card.ShowsConnect);
        var form = Assert.IsType<GitHubTokenForm>(card.TokenForm);

        form.Token.Text = "bad";
        await form.ConnectAsync();
        Assert.Equal(Loc.F(nameof(Strings.GitHub_TokenRefused), "Bad credentials"), form.Error);
        Assert.False(await appSession.GitHubSession.IsSignedInAsync());

        form.Token.Text = " github_pat_x ";
        await form.ConnectAsync();
        Assert.Null(form.Error);
        Assert.Equal(string.Empty, form.Token.Text);
        Assert.Equal("github_pat_x", await appSession.GitHubSession.AccessTokenAsync(CancellationToken.None));
        await UntilAsync(() => card.Account == Loc.F(nameof(Strings.GitHub_Connected), "octo"));
        Assert.True(card.ShowsConnected);
        Assert.DoesNotContain(_github.Keys, k => k.Contains("installations", StringComparison.Ordinal));

        Dialogs.Click(Dialogs.All<Button>(card).Single(b => b.IsEffectivelyVisible && b.Content as string == Loc.T(nameof(Strings.GitHub_Disconnect))));
        var message = await Dialogs.NextAsync(_window!);
        await Dialogs.ClickAsync(_window!, message, Loc.T(nameof(Strings.Action_OK)));
        Assert.False(await appSession.GitHubSession.IsSignedInAsync());
    }

    private void Connected() =>
        _github.On("GET user", """{"login":"octo"}""")
            .On("GET user/installations?per_page=100&page=1", """{"installations":[{"id":2,"account":{"login":"polhem-dev","type":"Organization"},"repository_selection":"selected"},{"id":1,"account":{"login":"octo","type":"User"},"repository_selection":"all"}]}""");

    private (AppSession AppSession, GitHubConnectionCard Card) Open(bool byToken = false)
    {
        var http = new HttpClient(_github, disposeHandler: false);
        var credentials = Task.FromResult<ICredentialStore>(new InMemoryCredentialStore());
        var appSession = new AppSession(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), credentials) { Http = http, GitHubByToken = byToken };
        appSession.GitHubSession = new GitHubSession(credentials, new GitHubSignIn(http, TimeProvider.System, (wait, token) => _delay(wait, token)), TimeProvider.System);
        _window = new SettingsWindow(appSession);
        _window.Show();
        _window.Sheet.SelectPage(SettingsPage.Connections);
        _window.Sheet.Connections.Open(ConnectionService.GitHub);
        Dispatcher.UIThread.RunJobs();
        return (appSession, _window.Sheet.Connections.GitHub);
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
