using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.GitHub;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.SignIn;
using PolhemMd.UnitTests.GitHub;
using PolhemMd.UnitTests.SignIn;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

/// <summary>Connecting GitHub through a popup, as the web version does (polhem-dev/polhem-md#379).</summary>
public sealed class GitHubPopupConnectTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly FakeGitHub _github = new();
    private readonly FakeAuthService _service = new(TimeProvider.System);
    private Window? _window;

    public void Dispose()
    {
        _window?.Close();
        _github.Dispose();
        _temp.Dispose();
    }

    [AvaloniaFact(DisplayName = "The card says to finish in GitHub's window, goes back without an error when it is closed, says why connecting failed, and then connects")]
    public async Task Card()
    {
        _github.On("GET user", """{"login":"octo"}""").On("GET user/installations?per_page=100&page=1", """{"installations":[]}""");
        var card = OpenCard();
        await card.ActivateAsync();

        _service.Popup = async (_, cancellationToken) =>
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException();
        };
        var connecting = card.SignInAsync();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(Loc.T(nameof(Strings.Connections_Connecting)), card.Status);
        Assert.Contains(Loc.T(nameof(Strings.GitHub_PopupWaiting)), Texts(card));
        Assert.Null(card.Code);
        Click(card, nameof(Strings.Action_Cancel));
        await connecting;
        Assert.Null(card.Error);
        Assert.True(card.ShowsConnect);

        _service.Popup = (address, _) => Task.FromResult(FakeAuthService.Back(address, "server_error"));
        await card.SignInAsync();
        Assert.Equal(Loc.F(nameof(Strings.GitHub_SignInFailed), Loc.T(nameof(Strings.SignIn_ServiceUnavailable))), card.Error);

        _service.Token("a");
        _service.Popup = (address, _) => Task.FromResult(FakeAuthService.Back(address));
        await card.SignInAsync();
        await UntilAsync(() => card.Account == Loc.F(nameof(Strings.GitHub_Connected), "octo"));
        Assert.True(card.ShowsConnected);
        Assert.Null(card.Error);
    }

    [AvaloniaFact(DisplayName = "The picker connects in place, saying only what to do in GitHub's window meanwhile, and then lists the repositories")]
    public async Task Picker()
    {
        Repositories();
        using var session = _service.Session();
        var picker = new RepositoryPicker(session, () => new GitHubClient(new HttpClient(_github, disposeHandler: false), session));
        Show(picker);
        await picker.LoadAsync();
        Assert.Contains(Loc.T(nameof(Strings.Repository_SignInHintPopup)), Texts(picker));

        var popup = new TaskCompletionSource<Uri>();
        _service.Popup = (_, _) => popup.Task;
        _service.Token("a");
        var connecting = picker.SignInAsync();
        Dispatcher.UIThread.RunJobs();
        Assert.Contains(Loc.T(nameof(Strings.GitHub_Connecting)), Texts(picker));
        Assert.DoesNotContain(Loc.T(nameof(Strings.GitHub_NotConnected)), Texts(picker));
        Assert.DoesNotContain(Loc.T(nameof(Strings.Repository_SignInHintPopup)), Texts(picker));

        popup.SetResult(FakeAuthService.Back(_service.Popups[0]));
        await connecting;
        await UntilAsync(() => picker.Repositories.Any());
        Assert.False(picker.ShowsNotConnected);
    }

    [AvaloniaFact(DisplayName = "A sign-in that ran out shows the picker as not connected, with no error")]
    public async Task PickerRanOut()
    {
        _service.Storage.Set(WebSignInProvider.GitHub.MarkKey, WebSignIn.ConnectedPrefix + "1");
        _service.SignInNeeded();
        using var session = _service.Session();
        var picker = new RepositoryPicker(session, () => new GitHubClient(new HttpClient(_github, disposeHandler: false), session));
        Show(picker);

        await picker.LoadAsync();

        Assert.True(picker.ShowsNotConnected);
        Assert.Null(picker.SignInError);
    }

    [AvaloniaFact(DisplayName = "The narrow layout's repository page connects in place and then lists the repositories; a sign-in that ran out shows it as not connected")]
    public async Task Page()
    {
        Repositories();
        _service.Storage.Set(WebSignInProvider.GitHub.MarkKey, WebSignIn.ConnectedPrefix + "1");
        _service.SignInNeeded().SignInNeeded().Token("a");
        using var session = _service.Session();
        var main = new MainView(AppSession(session));
        Show(main);
        await main.ShowRepositoriesAsync();
        await MainViewTests.SettledAsync(main);
        var page = Assert.IsType<RepositoryPage>(main.Pages.CurrentPage);
        await page.Loading;
        Assert.True(page.ShowsNotConnected);

        await Assert.IsType<GitHubConnectForm>(page.ConnectForm).SignInAsync();
        await page.Loading;

        Assert.False(page.ShowsNotConnected);
        Assert.Equal(["notes"], page.Rows.Select(r => AutomationProperties.GetName(r)));
    }

    private void Repositories() =>
        _github.On("GET user/installations?per_page=100&page=1", """{"installations":[{"id":1}]}""")
            .On("GET user/installations/1/repositories?per_page=100&page=1", """{"repositories":[{"name":"notes","owner":{"login":"octo"},"default_branch":"main"}]}""");

    private AppSession AppSession(GitHubWebSession session) =>
        new(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()))
        {
            Http = new HttpClient(_github, disposeHandler: false),
            GitHubSession = session,
        };

    private GitHubConnectionCard OpenCard()
    {
        var window = new SettingsWindow(AppSession(_service.Session()));
        _window = window;
        window.Show();
        window.Sheet.SelectPage(SettingsPage.Connections);
        window.Sheet.Connections.Open(ConnectionService.GitHub);
        Dispatcher.UIThread.RunJobs();
        return window.Sheet.Connections.GitHub;
    }

    private void Show(Control content)
    {
        _window = new Window { Width = 460, Height = 700, Content = content };
        _window.Show();
        Dispatcher.UIThread.RunJobs();
    }

    private static List<string?> Texts(Control root) =>
        [.. Dialogs.All<TextBlock>(root).Where(t => t.IsEffectivelyVisible).Select(t => t.Text)];

    private static void Click(Control root, string key) =>
        Dialogs.Click(Dialogs.All<Button>(root).Single(b => b.IsEffectivelyVisible && b.Content as string == Loc.T(key)));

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
