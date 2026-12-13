using PolhemMd.Credentials;
using PolhemMd.GoogleDrive;

namespace PolhemMd.UnitTests.GoogleDrive;

public sealed class DriveSessionTests : IDisposable
{
    private readonly ManualTimeProvider _time = new();
    private readonly FakeDriveSignIn _signIn = new();
    private readonly InMemoryCredentialStore _store = new();
    private readonly DriveSession _session;

    public DriveSessionTests() => _session = new DriveSession(Task.FromResult<ICredentialStore>(_store), _signIn, _time);

    public void Dispose() => _session.Dispose();

    [Fact(DisplayName = "With no kept tokens the app is not connected, and asking for a token opens no browser")]
    public async Task NotConnected()
    {
        Assert.Equal(DriveConnection.NotConnected, await _session.ConnectionAsync());

        var ex = await Assert.ThrowsAsync<DriveException>(() => _session.AccessTokenAsync(TestContext.Current.CancellationToken));

        Assert.Equal(DriveFailure.ReconnectNeeded, ex.Failure);
        Assert.Equal(0, _signIn.BrowserOpened);
    }

    [Fact(DisplayName = "Consent in the browser keeps the tokens and connects, and the account is kept once read")]
    public async Task Authorizes()
    {
        _signIn.Authorize = (_, _) => Task.FromResult(FakeDriveSignIn.Authorized("f1", "f2"));
        var changes = 0;
        _session.Changed += (_, _) => changes++;

        var authorization = await _session.AuthorizeAsync(DrivePick.Files);
        await _session.SetAccountAsync("octo@example.com");

        Assert.Equal(DriveAuthorizationStatus.Authorized, authorization.Status);
        Assert.Equal(["f1", "f2"], authorization.PickedFileIds);
        Assert.Equal([DrivePick.Files], _signIn.Picks);
        Assert.Equal(DriveConnection.Connected, await _session.ConnectionAsync());
        Assert.Equal("octo@example.com", await _session.AccountAsync());
        Assert.Equal("access-new", await _session.AccessTokenAsync(TestContext.Current.CancellationToken));
        Assert.Equal("access-new", DriveToken.Deserialize(_store.Get(DriveApp.CredentialAccount))!.AccessToken);
        Assert.Equal(2, changes);
    }

    [Fact(DisplayName = "A new consent takes the place of the kept tokens and forgets the account, which may be another one")]
    public async Task ReplacesConnection()
    {
        _store.Set(DriveApp.CredentialAccount, new DriveToken("old", null, "old-refresh", null, "octo@example.com").Serialize());
        _signIn.Authorize = (_, _) => Task.FromResult(FakeDriveSignIn.Authorized());

        await _session.AuthorizeAsync(DrivePick.None);

        var kept = DriveToken.Deserialize(_store.Get(DriveApp.CredentialAccount))!;
        Assert.Equal("access-new", kept.AccessToken);
        Assert.Equal("refresh-new", kept.RefreshToken);
        Assert.Null(kept.Account);
    }

    [Fact(DisplayName = "Only one authorization runs at a time: asking again while it waits gets the same one, and the browser opens once")]
    public async Task OneAuthorization()
    {
        var first = _session.AuthorizeAsync(DrivePick.Files);
        var second = _session.AuthorizeAsync(DrivePick.None);
        await WaitUntilAsync(() => _signIn.BrowserOpened == 1);

        Assert.Same(first, second);
        Assert.True(_session.IsAuthorizing);

        _session.CancelAuthorization();

        Assert.Equal(DriveAuthorizationStatus.Cancelled, (await first).Status);
        Assert.False(_session.IsAuthorizing);
        Assert.Equal(1, _signIn.BrowserOpened);
        Assert.Equal(DriveConnection.NotConnected, await _session.ConnectionAsync());
    }

    [Fact(DisplayName = "Asking to pick something else while an authorization waits ends at once as cancelled, without a second browser page")]
    public async Task OtherPickWhileAuthorizing()
    {
        var first = _session.AuthorizeAsync(DrivePick.Files);
        await WaitUntilAsync(() => _signIn.BrowserOpened == 1);

        var other = await _session.AuthorizeAsync(DrivePick.Folder);

        Assert.Equal(DriveAuthorizationStatus.Cancelled, other.Status);
        Assert.True(_session.IsAuthorizing);
        Assert.Equal(1, _signIn.BrowserOpened);
        _session.CancelAuthorization();
        await first;
    }

    [Fact(DisplayName = "An authorization that is cancelled or runs out of time ends there, keeps nothing and does not try again")]
    public async Task CancelledAuthorization()
    {
        _signIn.Authorize = (_, _) => Task.FromResult(DriveAuthorization.Cancelled);

        var authorization = await _session.AuthorizeAsync(DrivePick.Files);
        await Task.Delay(50, TestContext.Current.CancellationToken);

        Assert.Equal(DriveAuthorizationStatus.Cancelled, authorization.Status);
        Assert.Equal(1, _signIn.BrowserOpened);
        Assert.Null(_store.Get(DriveApp.CredentialAccount));
    }

    [Fact(DisplayName = "Disconnecting while Google's answer is on its way keeps no tokens")]
    public async Task DisconnectsDuringAnswer()
    {
        var answer = new TaskCompletionSource<DriveAuthorization>(TaskCreationOptions.RunContinuationsAsynchronously);
        _signIn.Authorize = (_, _) => answer.Task;
        var authorizing = _session.AuthorizeAsync(DrivePick.None);
        await WaitUntilAsync(() => _signIn.BrowserOpened == 1);

        await _session.DisconnectAsync();
        answer.SetResult(FakeDriveSignIn.Authorized());

        Assert.Equal(DriveAuthorizationStatus.Cancelled, (await authorizing).Status);
        Assert.Equal(DriveConnection.NotConnected, await _session.ConnectionAsync());
        Assert.Null(_store.Get(DriveApp.CredentialAccount));
    }

    [Fact(DisplayName = "A build without the client secret cannot connect, and opens no browser")]
    public async Task Unavailable()
    {
        using var session = new DriveSession(Task.FromResult<ICredentialStore>(_store), null, _time);

        var authorization = await session.AuthorizeAsync(DrivePick.Files);

        Assert.False(session.IsAvailable);
        Assert.Equal(DriveAuthorizationStatus.Failed, authorization.Status);
    }

    [Fact(DisplayName = "A token about to run out is refreshed before it is used, keeping the refresh token and the account")]
    public async Task Refreshes()
    {
        _store.Set(DriveApp.CredentialAccount, new DriveToken("a", _time.GetUtcNow().AddMinutes(2), "r", null, "octo@example.com").Serialize());

        Assert.Equal("access-2", await _session.AccessTokenAsync(TestContext.Current.CancellationToken));

        Assert.Equal(["r"], _signIn.Refreshed);
        var kept = DriveToken.Deserialize(_store.Get(DriveApp.CredentialAccount))!;
        Assert.Equal(new DriveToken("access-2", _time.GetUtcNow().AddHours(1), "r", null, "octo@example.com"), kept);
    }

    [Fact(DisplayName = "A token Drive refused is refreshed even before it runs out")]
    public async Task RefreshesRefused()
    {
        _store.Set(DriveApp.CredentialAccount, new DriveToken("a", null, "r", null, null).Serialize());

        Assert.Equal("a", await _session.AccessTokenAsync(TestContext.Current.CancellationToken));
        Assert.Equal("access-2", await _session.AccessTokenAsync(TestContext.Current.CancellationToken, refused: "a"));
    }

    [Fact(DisplayName = "A refresh token Google no longer takes asks the user to reconnect, keeps the account, and opens no browser")]
    public async Task RefreshRefused()
    {
        _store.Set(DriveApp.CredentialAccount, new DriveToken("a", _time.GetUtcNow(), "r", null, "octo@example.com").Serialize());
        _signIn.Refresh = _ => throw new DriveException(DriveFailure.ReconnectNeeded, "invalid_grant");
        var changes = 0;
        _session.Changed += (_, _) => changes++;

        var ex = await Assert.ThrowsAsync<DriveException>(() => _session.AccessTokenAsync(TestContext.Current.CancellationToken));
        var again = await Assert.ThrowsAsync<DriveException>(() => _session.AccessTokenAsync(TestContext.Current.CancellationToken));

        Assert.Equal(DriveFailure.ReconnectNeeded, ex.Failure);
        Assert.Equal(DriveFailure.ReconnectNeeded, again.Failure);
        Assert.Equal(DriveConnection.ReconnectNeeded, await _session.ConnectionAsync());
        Assert.Equal("octo@example.com", await _session.AccountAsync());
        // The second request does not ask Google again: the connection waits for the user.
        Assert.Equal(["r"], _signIn.Refreshed);
        Assert.Equal(1, changes);
        Assert.Equal(0, _signIn.BrowserOpened);
    }

    [Fact(DisplayName = "A refresh token past its seven days asks the user to reconnect without asking Google, and opens no browser")]
    public async Task RefreshRanOut()
    {
        var now = _time.GetUtcNow();
        _store.Set(DriveApp.CredentialAccount, new DriveToken("a", now.AddDays(7).AddHours(-1), "r", now.AddDays(7), null).Serialize());
        _time.Advance(TimeSpan.FromDays(7));

        var ex = await Assert.ThrowsAsync<DriveException>(() => _session.AccessTokenAsync(TestContext.Current.CancellationToken));

        Assert.Equal(DriveFailure.ReconnectNeeded, ex.Failure);
        Assert.Empty(_signIn.Refreshed);
        Assert.Equal(0, _signIn.BrowserOpened);
        Assert.Equal(DriveConnection.ReconnectNeeded, await _session.ConnectionAsync());
    }

    [Fact(DisplayName = "When Google cannot be reached to refresh, the connection stays and the next request tries again")]
    public async Task RefreshOffline()
    {
        _store.Set(DriveApp.CredentialAccount, new DriveToken("a", _time.GetUtcNow(), "r", null, null).Serialize());
        _signIn.Refresh = _ => throw new DriveException(DriveFailure.Other, "offline");

        var ex = await Assert.ThrowsAsync<DriveException>(() => _session.AccessTokenAsync(TestContext.Current.CancellationToken));

        Assert.Equal(DriveFailure.Other, ex.Failure);
        Assert.Equal(DriveConnection.Connected, await _session.ConnectionAsync());
        _signIn.Refresh = _ => FakeDriveSignIn.Response("access-3", refreshToken: null);
        Assert.Equal("access-3", await _session.AccessTokenAsync(TestContext.Current.CancellationToken));
    }

    [Fact(DisplayName = "Disconnecting forgets the tokens on this computer only, and stops an authorization waiting in the browser")]
    public async Task Disconnects()
    {
        _store.Set(DriveApp.CredentialAccount, new DriveToken("a", null, "r", null, "octo@example.com").Serialize());
        var waiting = _session.AuthorizeAsync(DrivePick.None);
        await WaitUntilAsync(() => _signIn.BrowserOpened == 1);

        await _session.DisconnectAsync();

        Assert.Equal(DriveAuthorizationStatus.Cancelled, (await waiting).Status);
        Assert.Equal(DriveConnection.NotConnected, await _session.ConnectionAsync());
        Assert.Null(_store.Get(DriveApp.CredentialAccount));
        // The session has no way to call Google's revoke endpoint: it only refreshes and authorizes.
        Assert.Empty(_signIn.Refreshed);
    }

    [Fact(DisplayName = "A sign-in that can pick on its own picks with the kept token while it lasts, keeps that token and opens no browser")]
    public async Task PicksWithKeptToken()
    {
        var kept = new DriveToken("a", _time.GetUtcNow().AddMinutes(30), null, null, "octo@example.com");
        _store.Set(DriveApp.CredentialAccount, kept.Serialize());
        var signIn = new PickingSignIn(_signIn);
        using var session = new DriveSession(Task.FromResult<ICredentialStore>(_store), signIn, _time);

        var authorization = await session.AuthorizeAsync(DrivePick.Files);

        Assert.Equal(DriveAuthorizationStatus.Authorized, authorization.Status);
        Assert.Equal(["p1"], authorization.PickedFileIds);
        Assert.Equal([("a", DrivePick.Files)], signIn.Picked);
        Assert.Equal(0, _signIn.BrowserOpened);
        Assert.Equal(kept, DriveToken.Deserialize(_store.Get(DriveApp.CredentialAccount)));
    }

    [Fact(DisplayName = "A sign-in that can pick on its own still asks Google when the kept token is about to run out, or when only connecting")]
    public async Task AsksGoogleWithoutUsableToken()
    {
        _store.Set(DriveApp.CredentialAccount, new DriveToken("a", _time.GetUtcNow().AddMinutes(2), null, null, null).Serialize());
        _signIn.Authorize = (_, _) => Task.FromResult(FakeDriveSignIn.Authorized("f1"));
        var signIn = new PickingSignIn(_signIn);
        using var session = new DriveSession(Task.FromResult<ICredentialStore>(_store), signIn, _time);

        await session.AuthorizeAsync(DrivePick.Files);
        await session.AuthorizeAsync(DrivePick.None);

        Assert.Empty(signIn.Picked);
        Assert.Equal([DrivePick.Files, DrivePick.None], _signIn.Picks);
    }

    /// <summary>A sign-in whose picker can show on its own, as the browser's can; it picks <c>p1</c>.</summary>
    private sealed class PickingSignIn(FakeDriveSignIn inner) : IDriveSignIn, IDrivePicker
    {
        public List<(string Token, DrivePick Pick)> Picked { get; } = [];

        public Task<DriveAuthorization> AuthorizeAsync(DrivePick pick, CancellationToken cancellationToken) => inner.AuthorizeAsync(pick, cancellationToken);

        public Task<Polhem.OAuth2.TokenResponse> RefreshAsync(string refreshToken, CancellationToken cancellationToken) => inner.RefreshAsync(refreshToken, cancellationToken);

        public Task<DriveAuthorization> PickAsync(string accessToken, DrivePick pick, CancellationToken cancellationToken)
        {
            Picked.Add((accessToken, pick));
            return Task.FromResult(new DriveAuthorization(DriveAuthorizationStatus.Authorized, null, ["p1"], null));
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 400 && !condition(); i++)
        {
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
        Assert.True(condition());
    }
}
