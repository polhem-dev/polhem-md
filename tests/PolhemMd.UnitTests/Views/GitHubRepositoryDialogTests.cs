using System.Net;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.GitHub;
using PolhemMd.Localization;
using PolhemMd.UnitTests.GitHub;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class GitHubRepositoryDialogTests : IDisposable
{
    private const string Installations = "GET user/installations?per_page=100&page=1";
    private const string Repositories = "GET user/installations/1/repositories?per_page=100&page=1";

    private readonly FakeGitHub _github = new();
    private readonly InMemoryCredentialStore _store = new();
    private GitHubSession? _session;
    private GitHubRepositoryDialog? _dialog;

    public void Dispose()
    {
        _dialog?.Close();
        _session?.Dispose();
        _github.Dispose();
    }

    [AvaloniaFact(DisplayName = "Not connected, the dialog connects GitHub in place with the code GitHub asks for, then lists the repositories")]
    public async Task ConnectsInPlace()
    {
        _github.On("POST login/device/code", """{"device_code":"d","user_code":"ABCD-1234","verification_uri":"https://github.com/login/device","interval":5,"expires_in":900}""")
            .On("POST login/oauth/access_token", """{"access_token":"a","expires_in":28800,"refresh_token":"r","refresh_token_expires_in":15724800}""")
            .On(Installations, """{"installations":[{"id":1}]}""")
            .On(Repositories, """{"repositories":[{"name":"a","owner":{"login":"o"}}]}""");
        var dialog = Dialog();

        await UntilAsync(() => dialog.Picker.ShowsNotConnected);
        await dialog.Picker.SignInAsync();
        await UntilAsync(() => dialog.Picker.Repositories.Any());

        Assert.False(dialog.Picker.ShowsNotConnected);
        Assert.True(await _session!.IsSignedInAsync());
        Assert.Equal(["o/a"], dialog.Picker.Repositories.Select(r => r.FullName));
    }

    [AvaloniaFact(DisplayName = "Connecting in the dialog shows the code while GitHub waits, and why it failed when it does")]
    public async Task SignInStates()
    {
        _github.On("POST login/device/code", """{"device_code":"d","user_code":"ABCD-1234","verification_uri":"https://github.com/login/device","interval":5,"expires_in":900}""")
            .On("POST login/oauth/access_token", """{"error":"access_denied","error_description":"The user declined."}""");
        var dialog = Dialog();
        await UntilAsync(() => dialog.Picker.ShowsNotConnected);

        await dialog.Picker.SignInAsync();

        Assert.Null(dialog.Picker.SignInCode);
        Assert.Equal(Loc.F(nameof(Strings.GitHub_SignInFailed), "The user declined."), dialog.Picker.SignInError);
        Assert.True(dialog.Picker.ShowsNotConnected);
    }

    [AvaloniaFact(DisplayName = "Connected, the dialog lists the installed repositories, filters them by name, and opens the one picked")]
    public async Task PicksRepository()
    {
        _github.On(Installations, """{"installations":[{"id":1}]}""")
            .On(Repositories, """{"repositories":[{"name":"b","owner":{"login":"o"}},{"name":"a","owner":{"login":"o"},"default_branch":"main"}]}""");
        await SignInAsync();
        var dialog = Dialog();

        await UntilAsync(() => dialog.Picker.Repositories.Any());
        Assert.False(dialog.Picker.ShowsNotConnected);
        Assert.Equal(["o/a", "o/b"], dialog.Picker.Repositories.Select(r => r.FullName));

        dialog.Picker.Filter("B");
        Assert.Equal(["o/b"], dialog.Picker.Repositories.Select(r => r.FullName));
        dialog.Picker.Pick(0);

        Assert.Equal("o/b", dialog.Picker.Result?.FullName);
    }

    [AvaloniaFact(DisplayName = "The dialog says when the app is installed on no repository, or why the list could not be read")]
    public async Task ListStates()
    {
        _github.On(Installations, HttpStatusCode.InternalServerError, """{"message":"Server Error"}""")
            .On(Installations, """{"installations":[]}""");
        await SignInAsync();
        var dialog = Dialog();

        await UntilAsync(() => dialog.Picker.Message == "Server Error");

        Dialogs.Click(Dialogs.All<Button>(dialog).Single(b => ToolTip.GetTip(b) as string == Loc.T(nameof(Strings.Sidebar_Refresh))));
        await UntilAsync(() => dialog.Picker.Message == Loc.T(nameof(Strings.GitHub_RepositoryNone)));
    }

    [AvaloniaFact(DisplayName = "The arrow keys in the filter move the choice in the list, and Open opens the repository chosen")]
    public async Task ArrowKeysAndOpen()
    {
        _github.On(Installations, """{"installations":[{"id":1}]}""")
            .On(Repositories, """{"repositories":[{"name":"a","owner":{"login":"o"}},{"name":"b","owner":{"login":"o"}},{"name":"c","owner":{"login":"o"}}]}""");
        await SignInAsync();
        var dialog = Dialog();
        await UntilAsync(() => dialog.Picker.Repositories.Any());
        var filter = Dialogs.All<TextBox>(dialog).Single(t => t.PlaceholderText == Loc.T(nameof(Strings.GitHub_Filter)));

        Press(filter, Key.Down);
        Press(filter, Key.Down);
        Press(filter, Key.Down);
        Press(filter, Key.Up);
        Dialogs.Click(Dialogs.Button(dialog, Loc.T(nameof(Strings.Url_Open))));

        Assert.Equal("o/b", dialog.Picker.Result?.FullName);
        Assert.False(dialog.Picker.SettingsRequested);
    }

    [AvaloniaFact(DisplayName = "Manage repositories ends the picker asking for the GitHub settings, with no repository picked")]
    public async Task AsksForSettings()
    {
        _github.On(Installations, """{"installations":[{"id":1}]}""")
            .On(Repositories, """{"repositories":[{"name":"a","owner":{"login":"o"}}]}""");
        await SignInAsync();
        var dialog = Dialog();
        await UntilAsync(() => dialog.Picker.Repositories.Any());
        var finished = false;
        dialog.Picker.Finished += (_, _) => finished = true;

        Dialogs.Click(Dialogs.Button(dialog, Loc.T(nameof(Strings.GitHub_ManageRepositories))));

        Assert.True(finished);
        Assert.True(dialog.Picker.SettingsRequested);
        Assert.Null(dialog.Picker.Result);
    }

    private static void Press(TextBox box, Key key) =>
        box.RaiseEvent(new KeyEventArgs { Key = key, RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent });

    private static async Task UntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 400 && !condition(); i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(5);
        }
        Assert.True(condition());
    }

    private async Task SignInAsync()
    {
        Session();
        await _session!.SignedInAsync(new GitHubToken("t", null, null, null));
    }

    private GitHubSession Session()
    {
        if (_session is null)
        {
            var http = new HttpClient(_github, disposeHandler: false);
            _session = new GitHubSession(Task.FromResult<ICredentialStore>(_store), new GitHubSignIn(http, TimeProvider.System, (_, _) => Task.CompletedTask), TimeProvider.System);
        }
        return _session;
    }

    private GitHubRepositoryDialog Dialog()
    {
        var session = Session();
        var http = new HttpClient(_github, disposeHandler: false);
        _dialog = new GitHubRepositoryDialog(session, () => new GitHubClient(http, session));
        _dialog.Show();
        Dispatcher.UIThread.RunJobs();
        return _dialog;
    }
}
