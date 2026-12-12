using PolhemMd.Credentials;
using PolhemMd.GitHub;

namespace PolhemMd.UnitTests.GitHub;

public sealed class GitHubSignInTests : IDisposable
{
    private const string Token = "POST login/oauth/access_token";

    private readonly FakeGitHub _github = new();
    private readonly ManualTimeProvider _time = new();
    private readonly List<TimeSpan> _waits = [];

    private GitHubSignIn SignIn() => new(new HttpClient(_github), _time, (wait, _) =>
    {
        _waits.Add(wait);
        _time.Advance(wait);
        return Task.CompletedTask;
    });

    public void Dispose() => _github.Dispose();

    [Fact(DisplayName = "Sign-in shows GitHub's code and asks for the token until the user entered it, slower when told")]
    public async Task DeviceFlow()
    {
        _github.On("POST login/device/code", """{"device_code":"d","user_code":"ABCD-1234","verification_uri":"https://github.com/login/device","interval":5,"expires_in":900}""")
            .On(Token, """{"error":"authorization_pending"}""")
            .On(Token, """{"error":"slow_down","interval":10}""")
            .On(Token, """{"access_token":"a","expires_in":28800,"refresh_token":"r","refresh_token_expires_in":15724800}""");
        var signIn = SignIn();

        var code = await signIn.StartAsync(TestContext.Current.CancellationToken);
        var token = await signIn.WaitAsync(code, TestContext.Current.CancellationToken);

        Assert.Equal("ABCD-1234", code.UserCode);
        Assert.Equal(new Uri("https://github.com/login/device"), code.VerificationUri);
        Assert.Equal("a", token.AccessToken);
        Assert.Equal([TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10)], _waits);
        Assert.Contains("client_id=" + GitHubApp.ClientId, _github.Requests[0].Body, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "A poll GitHub does not answer, as when iOS suspends the app while the user is in the browser, does not end the sign-in")]
    public async Task PollWithoutAnswer()
    {
        _github.On("POST login/device/code", """{"device_code":"d","user_code":"C","verification_uri":"https://github.com/login/device","interval":5,"expires_in":900}""")
            .Fail(Token)
            .On(Token, """{"access_token":"a","expires_in":28800,"refresh_token":"r","refresh_token_expires_in":15724800}""");
        var signIn = SignIn();
        var code = await signIn.StartAsync(TestContext.Current.CancellationToken);

        var token = await signIn.WaitAsync(code, TestContext.Current.CancellationToken);

        Assert.Equal("a", token.AccessToken);
        Assert.Equal(2, _github.Requests.Count(r => r.Key == Token));
    }

    [Fact(DisplayName = "A code that runs out while GitHub does not answer still ends the sign-in")]
    public async Task CodeRunsOutWithoutAnswer()
    {
        _github.On("POST login/device/code", """{"device_code":"d","user_code":"C","verification_uri":"https://github.com/login/device","interval":5,"expires_in":12}""")
            .Fail(Token);
        var signIn = SignIn();
        var code = await signIn.StartAsync(TestContext.Current.CancellationToken);

        var ex = await Assert.ThrowsAsync<GitHubException>(() => signIn.WaitAsync(code, TestContext.Current.CancellationToken));

        Assert.Equal(GitHubFailure.SignInNeeded, ex.Failure);
    }

    [Fact(DisplayName = "A declined sign-in means signing in again")]
    public async Task Declined()
    {
        _github.On("POST login/device/code", """{"device_code":"d","user_code":"C","verification_uri":"https://github.com/login/device","interval":5,"expires_in":900}""")
            .On(Token, """{"error":"access_denied","error_description":"The user declined."}""");
        var signIn = SignIn();
        var code = await signIn.StartAsync(TestContext.Current.CancellationToken);

        var ex = await Assert.ThrowsAsync<GitHubException>(() => signIn.WaitAsync(code, TestContext.Current.CancellationToken));

        Assert.Equal(GitHubFailure.SignInNeeded, ex.Failure);
        Assert.Equal("The user declined.", ex.Message);
    }

    [Fact(DisplayName = "A code that runs out before it is entered ends the sign-in")]
    public async Task CodeRunsOut()
    {
        _github.On("POST login/device/code", """{"device_code":"d","user_code":"C","verification_uri":"https://github.com/login/device","interval":5,"expires_in":12}""")
            .On(Token, """{"error":"authorization_pending"}""");
        var signIn = SignIn();
        var code = await signIn.StartAsync(TestContext.Current.CancellationToken);

        var ex = await Assert.ThrowsAsync<GitHubException>(() => signIn.WaitAsync(code, TestContext.Current.CancellationToken));

        Assert.Equal(GitHubFailure.SignInNeeded, ex.Failure);
        Assert.Equal(2, _github.Requests.Count(r => r.Key == Token));
    }

    [Fact(DisplayName = "A refresh sends the refresh token with no client secret")]
    public async Task Refresh()
    {
        _github.On(Token, """{"access_token":"b","expires_in":28800,"refresh_token":"r2","refresh_token_expires_in":15724800}""");

        var token = await SignIn().RefreshAsync("r1", TestContext.Current.CancellationToken);

        Assert.Equal("b", token.AccessToken);
        Assert.Equal("r2", token.RefreshToken);
        var body = _github.Requests.Single().Body!;
        Assert.Contains("grant_type=refresh_token", body, StringComparison.Ordinal);
        Assert.Contains("refresh_token=r1", body, StringComparison.Ordinal);
        Assert.DoesNotContain("client_secret", body, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "The session refreshes a token about to run out and keeps the new one before using it")]
    public async Task SessionRefreshes()
    {
        var store = new InMemoryCredentialStore();
        store.Set(GitHubApp.CredentialAccount, new GitHubToken("old", _time.GetUtcNow().AddMinutes(2), "r1", _time.GetUtcNow().AddDays(1)).Serialize());
        _github.On(Token, """{"access_token":"new","expires_in":28800,"refresh_token":"r2","refresh_token_expires_in":15724800}""");
        using var session = new GitHubSession(Task.FromResult<ICredentialStore>(store), SignIn(), _time);

        var access = await session.AccessTokenAsync(TestContext.Current.CancellationToken);

        Assert.Equal("new", access);
        Assert.Equal("r2", GitHubToken.Deserialize(store.Get(GitHubApp.CredentialAccount))!.RefreshToken);
    }

    [Fact(DisplayName = "A caller that stops waiting during a refresh does not lose the new refresh token")]
    public async Task SessionRefreshOutlivesCancellation()
    {
        var store = new InMemoryCredentialStore();
        store.Set(GitHubApp.CredentialAccount, new GitHubToken("old", _time.GetUtcNow().AddMinutes(2), "r1", _time.GetUtcNow().AddDays(1)).Serialize());
        using var github = new HeldRefresh("""{"access_token":"new","expires_in":28800,"refresh_token":"r2","refresh_token_expires_in":15724800}""");
        using var session = new GitHubSession(Task.FromResult<ICredentialStore>(store), new GitHubSignIn(new HttpClient(github), _time), _time);
        using var caller = new CancellationTokenSource();

        var access = session.AccessTokenAsync(caller.Token);
        await github.Received.WaitAsync(TestContext.Current.CancellationToken);
        await caller.CancelAsync();
        github.Answer();
        await access.WaitAsync(TestContext.Current.CancellationToken);

        var kept = GitHubToken.Deserialize(store.Get(GitHubApp.CredentialAccount))!;
        Assert.Equal("new", kept.AccessToken);
        Assert.Equal("r2", kept.RefreshToken);
        Assert.Equal("new", await session.AccessTokenAsync(TestContext.Current.CancellationToken));
    }

    [Fact(DisplayName = "The session keeps a token that does not need a refresh, and asks GitHub nothing")]
    public async Task SessionKeepsToken()
    {
        var store = new InMemoryCredentialStore();
        store.Set(GitHubApp.CredentialAccount, new GitHubToken("current", _time.GetUtcNow().AddHours(1), "r1", _time.GetUtcNow().AddDays(1)).Serialize());
        using var session = new GitHubSession(Task.FromResult<ICredentialStore>(store), SignIn(), _time);

        Assert.Equal("current", await session.AccessTokenAsync(TestContext.Current.CancellationToken));
        Assert.Empty(_github.Requests);
    }

    [Fact(DisplayName = "The session signs out when the refresh is refused, and says the user signs in again")]
    public async Task SessionSignsOutOnRefusedRefresh()
    {
        var store = new InMemoryCredentialStore();
        store.Set(GitHubApp.CredentialAccount, new GitHubToken("old", _time.GetUtcNow(), "r1", _time.GetUtcNow().AddDays(1)).Serialize());
        _github.On(Token, """{"error":"bad_refresh_token"}""");
        using var session = new GitHubSession(Task.FromResult<ICredentialStore>(store), SignIn(), _time);
        var changed = 0;
        session.Changed += (_, _) => changed++;

        var ex = await Assert.ThrowsAsync<GitHubException>(() => session.AccessTokenAsync(TestContext.Current.CancellationToken));

        Assert.Equal(GitHubFailure.SignInNeeded, ex.Failure);
        Assert.Null(store.Get(GitHubApp.CredentialAccount));
        Assert.False(await session.IsSignedInAsync());
        Assert.Equal(1, changed);
    }

    [Fact(DisplayName = "Signing in keeps the token, and signing out forgets it")]
    public async Task SignInAndOut()
    {
        var store = new InMemoryCredentialStore();
        using var session = new GitHubSession(Task.FromResult<ICredentialStore>(store), SignIn(), _time);
        Assert.False(await session.IsSignedInAsync());

        await session.SignedInAsync(new GitHubToken("a", null, null, null));
        Assert.True(await session.IsSignedInAsync());
        Assert.NotNull(store.Get(GitHubApp.CredentialAccount));

        await session.SignOutAsync();
        Assert.False(await session.IsSignedInAsync());
        Assert.Null(store.Get(GitHubApp.CredentialAccount));
    }

    /// <summary>
    /// Holds a refresh until the test answers it, honoring the request's cancellation as a real connection would.
    /// </summary>
    private sealed class HeldRefresh(string json) : HttpMessageHandler
    {
        private readonly TaskCompletionSource _received = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _answer = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Received => _received.Task;

        public void Answer() => _answer.SetResult();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            _received.SetResult();
            await _answer.Task.WaitAsync(cancellationToken);
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };
        }
    }
}
