using System.Net;
using PolhemMd.GitHub;
using PolhemMd.Localization;
using PolhemMd.SignIn;
using PolhemMd.UnitTests.SignIn;

namespace PolhemMd.UnitTests.GitHub;

public sealed class GitHubWebSessionTests
{
    private readonly ManualTimeProvider _time = new();
    private readonly FakeAuthService _service;

    public GitHubWebSessionTests() => _service = new FakeAuthService(_time);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string? Mark => _service.Storage.Get(WebSignInProvider.GitHub.MarkKey);

    [Fact(DisplayName = "Connecting opens the service in a popup at once, then gets the token, and keeps only a mark in the browser")]
    public async Task Connects()
    {
        _service.Token("a");
        using var session = _service.Session();
        var changes = 0;
        session.Changed += (_, _) => changes++;
        Assert.False(await session.IsSignedInAsync());

        var connecting = session.ConnectAsync(device => Assert.Null(device), Token);
        var address = Assert.Single(_service.Popups);
        await connecting;

        Assert.Matches("^/github/start\\?state=[0-9A-F]{32}&keep=1$", address.PathAndQuery);
        Assert.True(await session.IsSignedInAsync());
        Assert.Equal("a", await session.AccessTokenAsync(Token));
        Assert.Equal(["""/github/token {"keep":true}"""], _service.Posts);
        Assert.StartsWith(WebSignIn.ConnectedPrefix, Assert.Single(_service.Storage.Values), StringComparison.Ordinal);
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
        Assert.Equal(Loc.T(nameof(Strings.SignIn_ServiceUnavailable)), failed.Message);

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

        Assert.Equal(Loc.T(nameof(Strings.SignIn_NotKept)), ex.Message);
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
        _service.Storage.Set(WebSignInProvider.GitHub.MarkKey, WebSignIn.ConnectedPrefix + "1");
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
        _service.Storage.Set(WebSignInProvider.GitHub.MarkKey, WebSignIn.ConnectedPrefix + "1");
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
        _service.Storage.Set(WebSignInProvider.GitHub.MarkKey, WebSignIn.ConnectedPrefix + "1");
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
        Assert.Equal(WebSignIn.SigningOut, Mark);

        using var later = _service.Session();
        await later.StartAsync();
        Assert.Null(Mark);
        Assert.Equal("/github/signout {}", _service.Posts[^1]);

        var posts = _service.Posts.Count;
        await later.StartAsync();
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

    [Fact(DisplayName = "While a sign-out is on its way to the service, connecting waits for the user to try again, so its answer cannot drop the new sign-in")]
    public async Task ConnectsDuringSignOut()
    {
        _service.Token("a");
        using var session = _service.Session();
        await session.ConnectAsync(_ => { }, Token);
        var held = _service.Held = new TaskCompletionSource<(HttpStatusCode, string)>();
        var signingOut = session.SignOutAsync();

        var ex = await Assert.ThrowsAsync<GitHubException>(() => session.ConnectAsync(_ => { }, Token));
        Assert.Equal(Loc.F(nameof(Strings.SignIn_StillDisconnecting), "GitHub"), ex.Message);
        Assert.Single(_service.Popups);

        held.SetResult((HttpStatusCode.OK, "{}"));
        await signingOut;
        await session.ConnectAsync(_ => { }, Token);
        Assert.True(await session.IsSignedInAsync());
    }

    [Fact(DisplayName = "Connecting takes over from a sign-out the service has not heard of, which another tab then does not send; closing the popup leaves it to send")]
    public async Task ReplacesPendingSignOut()
    {
        _service.Storage.Set(WebSignInProvider.GitHub.MarkKey, WebSignIn.SigningOut);
        _service.Token("a");
        using var session = _service.Session();
        _service.Popup = (_, _) => Task.FromException<Uri>(new OperationCanceledException());
        await Assert.ThrowsAsync<OperationCanceledException>(() => session.ConnectAsync(_ => { }, Token));
        Assert.Equal(WebSignIn.SigningOut, Mark);

        _service.Popup = (address, _) =>
        {
            Assert.Equal(WebSignIn.Replacing, Mark);
            return Task.FromResult(FakeAuthService.Back(address));
        };
        await session.ConnectAsync(_ => { }, Token);

        Assert.True(await session.IsSignedInAsync());
        Assert.DoesNotContain(_service.Posts, p => p.StartsWith("/github/signout", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "A sign-in finished while the page was reloaded is used by the next run; one that was not leaves GitHub not connected")]
    public async Task AdoptsSignIn()
    {
        _service.Popup = (_, _) => Task.FromException<Uri>(new OperationCanceledException());
        _service.Token("a");
        using var before = _service.Session();
        await Assert.ThrowsAsync<OperationCanceledException>(() => before.ConnectAsync(_ => { }, Token));
        Assert.False(await before.IsSignedInAsync());

        using var after = _service.Session();
        await after.StartAsync();
        Assert.Equal("a", await after.AccessTokenAsync(Token));

        _service.Storage.Set(WebSignInProvider.GitHub.MarkKey, WebSignIn.Connecting);
        _service.Answers.Clear();
        _service.SignInNeeded();
        using var none = _service.Session();
        await none.StartAsync();
        Assert.Null(Mark);
    }

    [Fact(DisplayName = "A sign-in the user cancelled is ended by the next run, not used")]
    public async Task CancelledIsNotAdopted()
    {
        using var cancel = new CancellationTokenSource();
        _service.Popup = async (_, cancellationToken) =>
        {
            await cancel.CancelAsync();
            throw new OperationCanceledException(cancellationToken);
        };
        _service.Answer(HttpStatusCode.OK);
        using var session = _service.Session();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => session.ConnectAsync(_ => { }, cancel.Token));

        await session.StartAsync();

        Assert.Equal(["/github/signout {}"], _service.Posts);
        Assert.Null(Mark);
    }

    [Fact(DisplayName = "After another tab connected again, a tab uses the new sign-in, not the token it had")]
    public async Task OtherTabConnectsAgain()
    {
        _service.Token("a").Answer(HttpStatusCode.OK).Token("b").Token("b");
        using var here = _service.Session();
        using var other = _service.Session();
        await here.ConnectAsync(_ => { }, Token);

        await other.SignOutAsync();
        await other.ConnectAsync(_ => { }, Token);
        Assert.Equal("b", await here.AccessTokenAsync(Token));

        // Shown as not connected before the other tab connected, this one opens no popup of its own.
        await here.ConnectAsync(_ => { }, Token);
        Assert.Equal(2, _service.Popups.Count);
    }

    [Fact(DisplayName = "A service that could not answer is left alone for a while")]
    public async Task WaitsBeforeAskingAgain()
    {
        _service.Storage.Set(WebSignInProvider.GitHub.MarkKey, WebSignIn.ConnectedPrefix + "1");
        _service.Unreachable().Token("a");
        using var session = _service.Session();

        await Assert.ThrowsAsync<GitHubException>(() => session.AccessTokenAsync(Token));
        await Assert.ThrowsAsync<GitHubException>(() => session.AccessTokenAsync(Token));
        Assert.Single(_service.Posts);

        _time.Advance(TimeSpan.FromSeconds(11));
        Assert.Equal("a", await session.AccessTokenAsync(Token));
    }

    [Fact(DisplayName = "When the service never heard that the sign-in is not to be kept, the next run signs out")]
    public async Task KeepNotTold()
    {
        _service.Token("a").Unreachable().Answer(HttpStatusCode.OK);
        using var session = _service.Session();
        await session.ConnectAsync(_ => { }, Token);
        _service.Keeps = false;
        await session.KeepChangedAsync();
        Assert.True(await session.IsSignedInAsync());

        using var later = _service.Session();
        await later.StartAsync();

        Assert.Equal("/github/signout {}", _service.Posts[^1]);
        Assert.Empty(_service.Storage);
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
