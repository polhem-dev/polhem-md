using System.Net;
using PolhemMd.GitHub;
using PolhemMd.Localization;

namespace PolhemMd.UnitTests.GitHub;

public sealed class GitHubWebSessionTests
{
    private readonly ManualTimeProvider _time = new();
    private readonly FakeAuthService _service;

    public GitHubWebSessionTests() => _service = new FakeAuthService(_time);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string? Mark => _service.Storage.Get(GitHubWebSession.MarkKey);

    [Fact(DisplayName = "Connecting opens the service in a popup at once, then gets the token, and keeps only a mark in the browser")]
    public async Task Connects()
    {
        _service.Token("a");
        using var session = _service.Session();
        var changes = 0;
        session.Changed += (_, _) => changes++;
        Assert.False(await session.IsSignedInAsync());

        var connecting = session.ConnectAsync(_ => Assert.Fail("The popup needs no code."), Token);
        var address = Assert.Single(_service.Popups);
        await connecting;

        Assert.Matches("^/github/start\\?state=[0-9A-F]{32}&keep=1$", address.PathAndQuery);
        Assert.True(await session.IsSignedInAsync());
        Assert.Equal("a", await session.AccessTokenAsync(Token));
        Assert.Equal(["""/github/token {"keep":true}"""], _service.Posts);
        Assert.Equal([GitHubWebSession.Connected], _service.Storage.Values);
        Assert.Equal(1, changes);
    }

    [Fact(DisplayName = "A sign-in the user does not let the browser keep is asked for as one that ends with the browser")]
    public async Task NotKept()
    {
        _service.Keeps = false;
        _service.Token("a");
        using var session = _service.Session();

        await session.ConnectAsync(_ => { }, Token);

        Assert.EndsWith("&keep=0", _service.Popups[0].Query, StringComparison.Ordinal);
        Assert.Equal(["""/github/token {"keep":false}"""], _service.Posts);

        _service.Keeps = true;
        await session.KeepChangedAsync();
        Assert.Equal("""/github/token {"keep":true}""", _service.Posts[^1]);
    }

    [Fact(DisplayName = "Declining on GitHub ends connecting as closing the popup does; an answer to another sign-in, or a failed one, is an error")]
    public async Task PopupFailures()
    {
        using var session = _service.Session();

        _service.Popup = (address, _) => Task.FromResult(FakeAuthService.Back(address, "access_denied"));
        await Assert.ThrowsAsync<OperationCanceledException>(() => session.ConnectAsync(_ => { }, Token));

        _service.Popup = (address, _) => Task.FromResult(FakeAuthService.Back(address, "server_error"));
        var failed = await Assert.ThrowsAsync<GitHubException>(() => session.ConnectAsync(_ => { }, Token));
        Assert.Equal(Loc.T(nameof(Strings.GitHub_ServiceUnavailable)), failed.Message);

        _service.Popup = (_, _) => Task.FromResult(new Uri("https://app.test/callback.html?state=other"));
        await Assert.ThrowsAsync<GitHubException>(() => session.ConnectAsync(_ => { }, Token));

        Assert.False(await session.IsSignedInAsync());
        Assert.Empty(_service.Posts);
    }

    [Fact(DisplayName = "A browser that kept no cookie is said so, and leaves GitHub not connected")]
    public async Task CookieRefused()
    {
        _service.SignInNeeded();
        using var session = _service.Session();

        var ex = await Assert.ThrowsAsync<GitHubException>(() => session.ConnectAsync(_ => { }, Token));

        Assert.Equal(Loc.T(nameof(Strings.GitHub_SignInNotKept)), ex.Message);
        Assert.Null(Mark);
    }

    [Fact(DisplayName = "Once GitHub sent the popup back, the user is connected even when the token does not come yet")]
    public async Task ConnectedWithoutToken()
    {
        _service.Unreachable().Token("a");
        using var session = _service.Session();

        await session.ConnectAsync(_ => { }, Token);

        Assert.True(await session.IsSignedInAsync());
        Assert.Equal("a", await session.AccessTokenAsync(Token));
    }

    [Fact(DisplayName = "A later run knows it is connected without asking the service, and asks for the token when first needed")]
    public async Task LaterRun()
    {
        _service.Storage.Set(GitHubWebSession.MarkKey, GitHubWebSession.Connected);
        _service.Token("a").Token("b");
        using var session = _service.Session();
        Assert.True(await session.IsSignedInAsync());
        Assert.Empty(_service.Posts);

        Assert.Equal("a", await session.AccessTokenAsync(Token));
        Assert.Equal("a", await session.AccessTokenAsync(Token));
        Assert.Single(_service.Posts);

        _time.Advance(TimeSpan.FromHours(8));
        Assert.Equal("b", await session.AccessTokenAsync(Token));
    }

    [Theory(DisplayName = "A service that cannot answer for now does not sign the user out")]
    [InlineData(HttpStatusCode.TooManyRequests, "{}")]
    [InlineData(HttpStatusCode.BadGateway, "{}")]
    [InlineData(HttpStatusCode.OK, "<html>")]
    [InlineData(HttpStatusCode.OK, "[]")]
    public async Task Transient(HttpStatusCode status, string body)
    {
        _service.Storage.Set(GitHubWebSession.MarkKey, GitHubWebSession.Connected);
        _service.Answer(status, body);
        using var session = _service.Session();

        var ex = await Assert.ThrowsAsync<GitHubException>(() => session.AccessTokenAsync(Token));

        Assert.Equal(GitHubFailure.Other, ex.Failure);
        Assert.True(await session.IsSignedInAsync());
    }

    [Fact(DisplayName = "A token about to run out is still used while the service cannot renew it")]
    public async Task UsesTokenToTheEnd()
    {
        _service.Token("a", minutes: 60).Unreachable();
        using var session = _service.Session();
        await session.ConnectAsync(_ => { }, Token);

        _time.Advance(TimeSpan.FromMinutes(59));
        Assert.Equal("a", await session.AccessTokenAsync(Token));

        _time.Advance(TimeSpan.FromMinutes(2));
        await Assert.ThrowsAsync<GitHubException>(() => session.AccessTokenAsync(Token));
        Assert.True(await session.IsSignedInAsync());
    }

    [Fact(DisplayName = "The service refusing twice means the sign-in ran out; refusing once does not")]
    public async Task RunsOut()
    {
        _service.Storage.Set(GitHubWebSession.MarkKey, GitHubWebSession.Connected);
        _service.SignInNeeded().Token("a", minutes: 1).SignInNeeded();
        using var session = _service.Session();
        var changes = 0;
        session.Changed += (_, _) => changes++;

        Assert.Equal("a", await session.AccessTokenAsync(Token));
        Assert.Equal(0, changes);

        _time.Advance(TimeSpan.FromHours(1));
        var ex = await Assert.ThrowsAsync<GitHubException>(() => session.AccessTokenAsync(Token));

        Assert.Equal(GitHubFailure.SignInNeeded, ex.Failure);
        Assert.Null(Mark);
        Assert.Equal(1, changes);
    }

    [Fact(DisplayName = "A token GitHub refuses is replaced when the service has another, and means signing in again when it has the same")]
    public async Task Refused()
    {
        _service.Token("a").Token("b").Token("b");
        using var session = _service.Session();
        await session.ConnectAsync(_ => { }, Token);

        Assert.True(await session.RefusedAsync("a"));
        Assert.True(await session.RefusedAsync("a"));
        Assert.Equal(2, _service.Posts.Count);
        Assert.Equal("b", await session.AccessTokenAsync(Token));

        Assert.False(await session.RefusedAsync("b"));
        Assert.False(await session.IsSignedInAsync());
    }

    [Fact(DisplayName = "Disconnecting signs the user out at once; a service that cannot be reached is told in a later run")]
    public async Task SignsOut()
    {
        _service.Token("a").Unreachable().Answer(HttpStatusCode.OK, """{"revoked":true}""");
        using var session = _service.Session();
        await session.ConnectAsync(_ => { }, Token);

        await session.SignOutAsync();
        Assert.False(await session.IsSignedInAsync());
        await Assert.ThrowsAsync<GitHubException>(() => session.AccessTokenAsync(Token));
        Assert.Equal(GitHubWebSession.SigningOut, Mark);

        using var later = _service.Session();
        await later.FinishSignOutAsync();
        Assert.Null(Mark);
        Assert.Equal("/github/signout {}", _service.Posts[^1]);

        var posts = _service.Posts.Count;
        await later.FinishSignOutAsync();
        Assert.Equal(posts, _service.Posts.Count);
    }

    [Fact(DisplayName = "A sign-out in another tab ends the sign-in here, though this tab still has a token")]
    public async Task OtherTabSignsOut()
    {
        _service.Token("a").Answer(HttpStatusCode.OK);
        using var here = _service.Session();
        using var other = _service.Session();
        await here.ConnectAsync(_ => { }, Token);

        await other.SignOutAsync();

        var ex = await Assert.ThrowsAsync<GitHubException>(() => here.AccessTokenAsync(Token));
        Assert.Equal(GitHubFailure.SignInNeeded, ex.Failure);
    }

    [Fact(DisplayName = "A request whose token GitHub refuses is sent once more with the service's new one")]
    public async Task RetriesRequest()
    {
        using var github = new FakeGitHub();
        github.On("GET user", HttpStatusCode.Unauthorized, """{"message":"Bad credentials"}""").On("GET user", """{"login":"octo"}""");
        _service.Token("a").Token("b");
        using var session = _service.Session();
        await session.ConnectAsync(_ => { }, Token);

        Assert.Equal("octo", await new GitHubClient(new HttpClient(github), session).UserLoginAsync(Token));

        Assert.Equal(["Bearer a", "Bearer b"], github.Requests.Select(r => r.Authorization));
    }
}
