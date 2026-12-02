using System.Net;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.GitHub;
using PolhemMd.Localization;
using PolhemMd.UnitTests.GitHub;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class GitHubPanelTests : IDisposable
{
    private const string Installations = "GET user/installations?per_page=100&page=1";
    private const string Repositories = "GET user/installations/1/repositories?per_page=100&page=1";
    private const string DeviceCode = """{"device_code":"d","user_code":"ABCD-1234","verification_uri":"https://github.com/login/device","interval":5,"expires_in":900}""";

    private readonly FakeGitHub _github = new();
    private readonly InMemoryCredentialStore _store = new();
    private readonly Window _window = new();
    private Func<TimeSpan, CancellationToken, Task> _delay = (_, _) => Task.CompletedTask;
    private GitHubSession? _session;
    private GitHubPanel? _panel;

    public void Dispose()
    {
        _window.Close();
        _panel?.Dispose();
        _session?.Dispose();
        _github.Dispose();
    }

    [AvaloniaFact(DisplayName = "Signed out, the panel asks the user to sign in; signed in with GitHub's code, it lists the installed repositories")]
    public async Task SignsIn()
    {
        _github.On("POST login/device/code", DeviceCode)
            .On("POST login/oauth/access_token", """{"access_token":"a","expires_in":28800,"refresh_token":"r","refresh_token_expires_in":15724800}""");
        Installed();
        var panel = Panel();

        await panel.ActivateAsync();
        Assert.True(panel.ShowsSignIn);

        await panel.SignInAsync();
        await UntilAsync(() => panel.Repositories.Any());

        Assert.True(await _session!.IsSignedInAsync());
        Assert.True(panel.ShowsRepositories);
        Assert.Equal(["o/a", "o/b"], panel.Repositories.Select(r => r.FullName));
    }

    [AvaloniaFact(DisplayName = "The panel shows GitHub's code while waiting for the user to enter it, and Cancel ends the sign-in")]
    public async Task CancelsSignIn()
    {
        _github.On("POST login/device/code", DeviceCode).On("POST login/oauth/access_token", """{"error":"authorization_pending"}""");
        _delay = (_, cancellationToken) => Task.Delay(Timeout.Infinite, cancellationToken);
        var panel = Panel();

        var signingIn = panel.SignInAsync();
        await UntilAsync(() => panel.Code == "ABCD-1234");
        Dialogs.Click(Dialogs.Button(_window, Loc.T(nameof(Strings.Action_Cancel))));
        await signingIn;

        Assert.Null(panel.Code);
        Assert.Null(panel.Error);
        Assert.False(await _session!.IsSignedInAsync());
    }

    [AvaloniaFact(DisplayName = "A sign-in the user declined says why on the panel")]
    public async Task SignInDeclined()
    {
        _github.On("POST login/device/code", DeviceCode)
            .On("POST login/oauth/access_token", """{"error":"access_denied","error_description":"The user declined."}""");
        var panel = Panel();

        await panel.SignInAsync();

        Assert.Equal(Loc.F(nameof(Strings.GitHub_SignInFailed), "The user declined."), panel.Error);
    }

    [AvaloniaFact(DisplayName = "Picking a repository asks for its files; going back lists the repositories again")]
    public async Task PicksRepository()
    {
        Installed();
        var panel = await SignedInPanelAsync();
        GitHubRepository? picked = null;
        panel.RepositoryPicked += (_, repository) => picked = repository;

        await panel.ActivateAsync();
        panel.Pick(1);
        Assert.Equal("o/b", picked?.FullName);

        panel.ShowRepository(picked!, "main", ["main"], GitHubTree.Build(["README.md"]), false);
        Assert.True(panel.ShowsTree);
        Assert.Equal(picked, panel.Tree.Repository);
        await panel.ActivateAsync();
        Assert.True(panel.ShowsTree);

        panel.ShowRepositories();
        Assert.True(panel.ShowsRepositories);
        Assert.Null(Dialogs.All<ListBox>(panel).Single().SelectedItem);
    }

    [AvaloniaFact(DisplayName = "The panel says when the app is installed on no repository, or why the list could not be read, and refreshes it")]
    public async Task ListStates()
    {
        _github.On(Installations, HttpStatusCode.InternalServerError, """{"message":"Server Error"}""")
            .On(Installations, """{"installations":[]}""");
        var panel = await SignedInPanelAsync();

        await UntilAsync(() => panel.Error == "Server Error");

        Dialogs.Click(Dialogs.All<Button>(panel).Single(b => ToolTip.GetTip(b) as string == Loc.T(nameof(Strings.Sidebar_Refresh)) && b.IsEffectivelyVisible));
        await UntilAsync(() => panel.Error == Loc.T(nameof(Strings.GitHub_RepositoryNone)));
        Dialogs.Click(Dialogs.All<Button>(panel).First(b => b.IsEffectivelyVisible && b.Content as string == Loc.T(nameof(Strings.GitHub_RepositoryInstall))));
    }

    [AvaloniaFact(DisplayName = "Sign Out on the panel asks to sign out, and once signed out the panel asks to sign in again")]
    public async Task SignsOut()
    {
        Installed();
        var panel = await SignedInPanelAsync();
        var asked = 0;
        panel.SignOutRequested += (_, _) => asked++;
        await panel.ActivateAsync();

        Dialogs.Click(Dialogs.All<Button>(panel).First(b => b.IsEffectivelyVisible && Dialogs.All<TextBlock>(b).Any(t => t.Text == Loc.T(nameof(Strings.GitHub_SignOut)))));
        await _session!.SignOutAsync();
        await UntilAsync(() => panel.ShowsSignIn);

        Assert.Equal(1, asked);
    }

    private void Installed() =>
        _github.On(Installations, """{"installations":[{"id":1}]}""")
            .On(Repositories, """{"repositories":[{"name":"b","owner":{"login":"o"}},{"name":"a","owner":{"login":"o"},"default_branch":"main"}]}""");

    private async Task<GitHubPanel> SignedInPanelAsync()
    {
        var panel = Panel();
        await _session!.SignedInAsync(new GitHubToken("t", null, null, null));
        Dispatcher.UIThread.RunJobs();
        return panel;
    }

    private GitHubPanel Panel()
    {
        var http = new HttpClient(_github, disposeHandler: false);
        _session = new GitHubSession(Task.FromResult<ICredentialStore>(_store), new GitHubSignIn(http, TimeProvider.System, (wait, token) => _delay(wait, token)), TimeProvider.System);
        _panel = new GitHubPanel(_session, () => new GitHubClient(http, _session));
        _window.Content = _panel;
        _window.Show();
        return _panel;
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
