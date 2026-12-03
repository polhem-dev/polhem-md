using System.Net;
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

public sealed class GitHubPanelTests : IDisposable
{
    private const string Installations = "GET user/installations?per_page=100&page=1";
    private const string Repositories = "GET user/installations/1/repositories?per_page=100&page=1";

    private readonly FakeGitHub _github = new();
    private readonly InMemoryCredentialStore _store = new();
    private readonly AppSettings _settings = new();
    private readonly Window _window = new();
    private GitHubSession? _session;
    private GitHubPanel? _panel;

    public void Dispose()
    {
        _window.Close();
        _panel?.Dispose();
        _session?.Dispose();
        _github.Dispose();
    }

    [AvaloniaFact(DisplayName = "Not connected, the panel points to the settings to connect GitHub; connected, it lists the installed repositories")]
    public async Task PointsToSettings()
    {
        Installed();
        var panel = Panel();
        var asked = 0;
        panel.ConnectRequested += (_, _) => asked++;

        await panel.ActivateAsync();
        Assert.True(panel.ShowsNotConnected);
        Dialogs.Click(Dialogs.Button(_window, Loc.T(nameof(Strings.GitHub_ConnectInSettings))));
        Assert.Equal(1, asked);

        await _session!.SignedInAsync(new GitHubToken("t", null, null, null));
        await UntilAsync(() => panel.Repositories.Any());

        Assert.True(panel.ShowsRepositories);
        Assert.Equal(["o/a", "o/b"], panel.Repositories.Select(r => r.FullName));
        Assert.Equal(Loc.T(nameof(Strings.GitHub_PickRepository)), panel.PickerText);
    }

    [AvaloniaFact(DisplayName = "Picking a repository asks for its default branch; the picker then heads its files with its name, and offers the others to switch to")]
    public async Task PicksRepository()
    {
        Installed();
        var panel = await SignedInPanelAsync();
        var picks = new List<GitHubRepositoryPick>();
        panel.RepositoryPicked += (_, pick) => picks.Add(pick);

        await panel.ActivateAsync();
        panel.Pick(1);
        Assert.Equal("o/b", Assert.Single(picks).Repository.FullName);
        Assert.Null(picks[0].Branch);

        panel.ShowRepository(picks[0].Repository, "main", ["main"], GitHubTree.Build(["README.md"]), false);
        Assert.True(panel.ShowsTree);
        Assert.False(panel.ShowsRepositories);
        Assert.Equal("b", panel.PickerText);
        // The picker heads the repository's files, in the place of a folder's name.
        Dispatcher.UIThread.RunJobs();
        Assert.Contains(Dialogs.All<Button>(panel.Tree), b => Avalonia.Automation.AutomationProperties.GetName(b) == Loc.T(nameof(Strings.GitHub_PickRepository)));
        await panel.ActivateAsync();
        Assert.True(panel.ShowsTree);

        Assert.Equal(["o/a", "o/b"], panel.Filter(string.Empty).Select(r => r.FullName));
        Assert.Equal(["o/a"], panel.Filter("A").Select(r => r.FullName));
    }

    [AvaloniaFact(DisplayName = "The repository last listed opens again at its branch, once the panel lists the repositories")]
    public async Task RestoresLast()
    {
        Installed();
        _settings.LastGitHubRepository = "O/A";
        _settings.LastGitHubBranch = "draft";
        var picks = new List<GitHubRepositoryPick>();

        var panel = await SignedInPanelAsync(p => p.RepositoryPicked += (_, pick) => picks.Add(pick));
        await UntilAsync(() => picks.Count > 0);
        await panel.ActivateAsync();

        var pick = Assert.Single(picks);
        Assert.Equal("o/a", pick.Repository.FullName);
        Assert.Equal("draft", pick.Branch);
    }

    [AvaloniaFact(DisplayName = "A repository last listed that the app no longer reaches is forgotten, not opened")]
    public async Task ForgetsUnreachable()
    {
        Installed();
        _settings.LastGitHubRepository = "o/gone";
        _settings.LastGitHubBranch = "main";
        var picks = 0;

        var panel = await SignedInPanelAsync(p => p.RepositoryPicked += (_, _) => picks++);
        await UntilAsync(() => panel.Repositories.Any());

        Assert.Equal(0, picks);
        Assert.Null(_settings.LastGitHubRepository);
        Assert.Null(_settings.LastGitHubBranch);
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
    }

    [AvaloniaFact(DisplayName = "Disconnecting GitHub turns the panel back to pointing to the settings")]
    public async Task Disconnects()
    {
        Installed();
        var panel = await SignedInPanelAsync();
        await panel.ActivateAsync();
        Assert.False(panel.ShowsNotConnected);

        await _session!.SignOutAsync();
        await UntilAsync(() => panel.ShowsNotConnected);
    }

    private void Installed() =>
        _github.On(Installations, """{"installations":[{"id":1}]}""")
            .On(Repositories, """{"repositories":[{"name":"b","owner":{"login":"o"}},{"name":"a","owner":{"login":"o"},"default_branch":"main"}]}""");

    private async Task<GitHubPanel> SignedInPanelAsync(Action<GitHubPanel>? prepare = null)
    {
        var panel = Panel();
        prepare?.Invoke(panel);
        await _session!.SignedInAsync(new GitHubToken("t", null, null, null));
        Dispatcher.UIThread.RunJobs();
        return panel;
    }

    private GitHubPanel Panel()
    {
        var http = new HttpClient(_github, disposeHandler: false);
        _session = new GitHubSession(Task.FromResult<ICredentialStore>(_store), new GitHubSignIn(http, TimeProvider.System, (_, _) => Task.CompletedTask), TimeProvider.System);
        _panel = new GitHubPanel(_session, () => new GitHubClient(http, _session), _settings);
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
