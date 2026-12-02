using System.Net;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using PolhemMd.Credentials;
using PolhemMd.GitHub;
using PolhemMd.Localization;
using PolhemMd.UnitTests.GitHub;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class GitHubDialogTests : IDisposable
{
    private const string Installations = "GET user/installations?per_page=100&page=1";
    private const string Repositories = "GET user/installations/1/repositories?per_page=100&page=1";
    private static readonly GitHubFile s_file = new("o", "r", "main", "README.md");

    private readonly FakeGitHub _github = new();
    private readonly Window _owner = new();

    public GitHubDialogTests() => _owner.Show();

    public void Dispose()
    {
        _owner.Close();
        _github.Dispose();
    }

    [AvaloniaFact(DisplayName = "The repository dialog lists the repositories the app is installed on and returns the one picked")]
    public async Task PicksRepository()
    {
        _github.On(Installations, """{"installations":[{"id":1}]}""")
            .On(Repositories, """{"repositories":[{"name":"b","owner":{"login":"o"}},{"name":"a","owner":{"login":"o"},"default_branch":"main"}]}""");

        var showing = GitHubRepositoryDialog.ShowAsync(_owner, _github.SignedInClient());
        var dialog = await Dialogs.NextAsync(_owner);
        var list = Dialogs.All<ListBox>(dialog).Single();
        Assert.Equal(["o/a", "o/b"], list.Items.Cast<GitHubRepository>().Select(r => r.FullName));
        Dialogs.Click(Dialogs.Button(dialog, Loc.T(nameof(Strings.Sidebar_Refresh))));
        Dialogs.Click(Dialogs.Button(dialog, Loc.T(nameof(Strings.GitHub_RepositoryInstall))));
        await Dialogs.NextAsync(_owner);
        list.SelectedIndex = 1;
        Dialogs.Click(Dialogs.Button(dialog, Loc.T(nameof(Strings.GitHub_RepositoryOpen))));

        Assert.Equal("o/b", (await showing)!.FullName);
        Assert.Equal(2, _github.Requests.Count(r => r.Key == Installations));
    }

    [AvaloniaFact(DisplayName = "The repository dialog says when the app is installed on no repository, and returns nothing when cancelled")]
    public async Task NoRepositories()
    {
        _github.On(Installations, """{"installations":[]}""");

        var showing = GitHubRepositoryDialog.ShowAsync(_owner, _github.SignedInClient());
        var dialog = await Dialogs.NextAsync(_owner);
        Assert.Contains(Dialogs.All<TextBlock>(dialog), t => t.IsVisible && t.Text == Loc.T(nameof(Strings.GitHub_RepositoryNone)));
        Dialogs.Click(Dialogs.Button(dialog, Loc.T(nameof(Strings.Action_Cancel))));

        Assert.Null(await showing);
    }

    [AvaloniaFact(DisplayName = "The repository dialog says why GitHub could not list the repositories")]
    public async Task RepositoriesFail()
    {
        _github.On(Installations, HttpStatusCode.InternalServerError, """{"message":"Server Error"}""");

        var showing = GitHubRepositoryDialog.ShowAsync(_owner, _github.SignedInClient());
        var dialog = await Dialogs.NextAsync(_owner);
        Assert.Contains(Dialogs.All<TextBlock>(dialog), t => t.IsVisible && t.Text == "Server Error");
        dialog.Close();

        Assert.Null(await showing);
    }

    [AvaloniaFact(DisplayName = "The submit dialog asks for a message, and commits to the branch it names")]
    public async Task SubmitsDirectly()
    {
        var showing = GitHubSubmitDialog.ShowAsync(_owner, s_file, new GitHubSubmitPlan(Direct: true, Fork: false, "polhem-md/update-readme"));
        var dialog = await Dialogs.NextAsync(_owner);
        var message = Dialogs.All<TextBox>(dialog).First();
        Assert.Equal(Loc.F(nameof(Strings.GitHub_DefaultMessage), "README.md"), message.Text);
        var submit = Dialogs.Button(dialog, Loc.F(nameof(Strings.GitHub_CommitTo), "main"));

        message.Text = "  ";
        Dialogs.Click(submit);
        Assert.True(dialog.IsVisible);
        message.Text = "Fix the title";
        Dialogs.Click(submit);

        Assert.Equal(("Fix the title", "polhem-md/update-readme"), await showing);
    }

    [AvaloniaFact(DisplayName = "The submit dialog takes a branch name Git accepts for a pull request, and returns nothing when cancelled")]
    public async Task SubmitsPullRequest()
    {
        var showing = GitHubSubmitDialog.ShowAsync(_owner, s_file, new GitHubSubmitPlan(Direct: false, Fork: true, "polhem-md/update-readme"));
        var dialog = await Dialogs.NextAsync(_owner);
        var boxes = Dialogs.All<TextBox>(dialog).ToList();
        var submit = Dialogs.Button(dialog, Loc.F(nameof(Strings.GitHub_OpenPullRequestTo), "main"));

        boxes[1].Text = "has space";
        Dialogs.Click(submit);
        Assert.True(dialog.IsVisible);
        boxes[1].Text = "fix/title";
        Dialogs.Click(submit);
        Assert.Equal(("Update README.md", "fix/title"), await showing);

        var cancelled = GitHubSubmitDialog.ShowAsync(_owner, s_file, new GitHubSubmitPlan(Direct: false, Fork: false, "b"));
        dialog = await Dialogs.NextAsync(_owner);
        Dialogs.Click(Dialogs.Button(dialog, Loc.T(nameof(Strings.Action_Cancel))));
        Assert.Null(await cancelled);
    }

    [AvaloniaFact(DisplayName = "The sign-in dialog shows GitHub's code and closes once the user entered it, signed in")]
    public async Task SignsIn()
    {
        _github.On("POST login/device/code", """{"device_code":"d","user_code":"ABCD-1234","verification_uri":"https://github.com/login/device","interval":5,"expires_in":900}""")
            .On("POST login/oauth/access_token", """{"access_token":"a","expires_in":28800,"refresh_token":"r","refresh_token_expires_in":15724800}""");
        using var session = Session();

        var showing = GitHubSignInDialog.ShowAsync(_owner, session);

        Assert.True(await showing);
        Assert.True(await session.IsSignedInAsync());
    }

    [AvaloniaFact(DisplayName = "The sign-in dialog says why a sign-in the user declined did not happen")]
    public async Task SignInDeclined()
    {
        _github.On("POST login/device/code", """{"device_code":"d","user_code":"ABCD-1234","verification_uri":"https://github.com/login/device","interval":5,"expires_in":900}""")
            .On("POST login/oauth/access_token", """{"error":"access_denied","error_description":"The user declined."}""");
        using var session = Session();

        var showing = GitHubSignInDialog.ShowAsync(_owner, session);
        var dialog = await Dialogs.NextAsync(_owner);
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.Contains(Dialogs.All<SelectableTextBlock>(dialog), t => t.Text == "ABCD-1234");
        Assert.Contains(Dialogs.All<TextBlock>(dialog), t => t.IsVisible && t.Text == Loc.F(nameof(Strings.GitHub_SignInFailed), "The user declined."));
        Dialogs.Click(Dialogs.Button(dialog, Loc.T(nameof(Strings.Action_Cancel))));

        Assert.False(await showing);
    }

    private GitHubSession Session()
    {
        var http = new HttpClient(_github, disposeHandler: false);
        return new GitHubSession(Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()), new GitHubSignIn(http, TimeProvider.System, (_, _) => Task.CompletedTask), TimeProvider.System);
    }
}
