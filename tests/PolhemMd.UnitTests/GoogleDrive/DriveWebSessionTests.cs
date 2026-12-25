using System.Net;
using PolhemMd.Credentials;
using PolhemMd.GoogleDrive;
using PolhemMd.Localization;
using PolhemMd.SignIn;
using PolhemMd.UnitTests.SignIn;

namespace PolhemMd.UnitTests.GoogleDrive;

public sealed class DriveWebSessionTests
{
    private readonly ManualTimeProvider _time = new();
    private readonly FakeAuthService _service;
    private readonly InMemoryCredentialStore _credentials = new();
    private readonly List<(string Token, DrivePick Pick)> _pickers = [];
    private Func<CancellationToken, Task<IReadOnlyList<string>?>> _pick = _ => Task.FromResult<IReadOnlyList<string>?>(["f1"]);

    public DriveWebSessionTests() => _service = new FakeAuthService(_time);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static string MarkKey => WebSignInProvider.GoogleDrive.MarkKey;

    private string? Account => _service.Storage.Get(DriveWebSession.AccountKey);

    [Fact(DisplayName = "Connecting opens the service's Google sign-in in a popup at once and shows no picker; the browser keeps a mark and the account, not the token")]
    public async Task Connects()
    {
        _service.Token("secret-a", minutes: 60);
        using var session = Session();

        var connecting = session.AuthorizeAsync(DrivePick.None);
        var address = Assert.Single(_service.Popups);
        Assert.Equal(DriveAuthorizationStatus.Authorized, (await connecting).Status);
        await session.SetAccountAsync("octo@example.com");

        Assert.StartsWith("/google/start?", address.PathAndQuery, StringComparison.Ordinal);
        Assert.Empty(_pickers);
        Assert.Equal(DriveConnection.Connected, await session.ConnectionAsync());
        Assert.Equal("octo@example.com", await session.AccountAsync());
        Assert.Equal("secret-a", await session.AccessTokenAsync(Token));
        Assert.Equal(["""/google/token {"keep":true}"""], _service.Posts);
        Assert.DoesNotContain(_service.Storage.Values, v => v.Contains("secret", StringComparison.Ordinal));
        Assert.Null(_credentials.Get(DriveApp.CredentialAccount));

        using var later = Session();
        Assert.Equal(DriveConnection.Connected, await later.ConnectionAsync());
        Assert.Equal("octo@example.com", await later.AccountAsync());
        Assert.Single(_service.Posts);
    }

    [Fact(DisplayName = "After the token's hour, a request gets a new one from the service with no popup")]
    public async Task Renews()
    {
        _service.Token("a", minutes: 60).Token("b", minutes: 120);
        using var session = Session();
        await session.AuthorizeAsync(DrivePick.None);

        _time.Advance(TimeSpan.FromMinutes(61));

        Assert.Equal("b", await session.AccessTokenAsync(Token));
        Assert.Single(_service.Popups);
    }

    [Fact(DisplayName = "Picking connects first when needed, and later shows the picker alone, with a new token when the last one is about to run out")]
    public async Task Picks()
    {
        _service.Token("a", minutes: 60).Token("b", minutes: 120);
        using var session = Session();

        var first = await session.AuthorizeAsync(DrivePick.Files);
        _time.Advance(TimeSpan.FromMinutes(58));
        var second = await session.AuthorizeAsync(DrivePick.Folder);

        Assert.Equal(["f1"], first.PickedFileIds);
        Assert.Equal(DriveAuthorizationStatus.Authorized, second.Status);
        Assert.Equal([("a", DrivePick.Files), ("b", DrivePick.Folder)], _pickers);
        Assert.Single(_service.Popups);
    }

    [Fact(DisplayName = "Closing the picker ends as cancelled and stays connected; a picker that does not load fails")]
    public async Task PicksNothing()
    {
        _service.Token("a", minutes: 60);
        using var session = Session();
        _pick = _ => Task.FromResult<IReadOnlyList<string>?>(null);
        Assert.Equal(DriveAuthorizationStatus.Cancelled, (await session.AuthorizeAsync(DrivePick.Files)).Status);
        Assert.Equal(DriveConnection.Connected, await session.ConnectionAsync());

        _pick = _ => throw new InvalidOperationException("No key.");
        var failed = await session.AuthorizeAsync(DrivePick.Files);
        Assert.Equal(DriveAuthorizationStatus.Failed, failed.Status);
        Assert.Equal("No key.", failed.Error);
    }

    [Fact(DisplayName = "In Safari one popup connects and picks, and a later pick opens another at once; the page shows no picker")]
    public async Task PicksInPopup()
    {
        _service.Token("a", minutes: 60).Token("b", minutes: 60);
        _service.Popup = (address, _) => Task.FromResult(FakeAuthService.Back(address, picked: "f1,f2"));
        using var session = Session(picksInPopup: true);

        var first = await session.AuthorizeAsync(DrivePick.Files);
        await session.SetAccountAsync("octo@example.com");
        var picking = session.AuthorizeAsync(DrivePick.Folder);
        Assert.Equal(2, _service.Popups.Count);
        var second = await picking;

        Assert.Equal(DriveAuthorizationStatus.Authorized, first.Status);
        Assert.Equal(["f1", "f2"], first.PickedFileIds);
        Assert.Equal(["f1", "f2"], second.PickedFileIds);
        Assert.EndsWith("&keep=1&pick=files", _service.Popups[0].Query, StringComparison.Ordinal);
        Assert.EndsWith("&keep=1&pick=folder", _service.Popups[1].Query, StringComparison.Ordinal);
        Assert.Empty(_pickers);
        // The popup may have been used to choose another account, so the token and the address are read again.
        Assert.Equal("b", await session.AccessTokenAsync(Token));
        Assert.True(session.LacksAccount);
    }

    [Fact(DisplayName = "In Safari, connecting alone asks to pick nothing")]
    public async Task ConnectsAloneInSafari()
    {
        _service.Token("a", minutes: 60);
        using var session = Session(picksInPopup: true);

        Assert.Equal(DriveAuthorizationStatus.Authorized, (await session.AuthorizeAsync(DrivePick.None)).Status);

        Assert.DoesNotContain("pick=", Assert.Single(_service.Popups).Query, StringComparison.Ordinal);
    }

    [Theory(DisplayName = "In Safari, a pick that is declined, closed, fails or is stopped leaves the user connected, also while the popup is open")]
    [InlineData("declined", DriveAuthorizationStatus.Cancelled, true)]
    [InlineData("failed", DriveAuthorizationStatus.Failed, true)]
    [InlineData("closed", DriveAuthorizationStatus.Cancelled, false)]
    [InlineData("stopped", DriveAuthorizationStatus.Cancelled, false)]
    public async Task PopupPickEndsWithoutFiles(string how, object status, bool isSameSignIn)
    {
        Connected("octo@example.com");
        _service.Token("a", minutes: 60).Token("b", minutes: 60);
        using var session = Session(picksInPopup: true);
        var popup = new TaskCompletionSource<Uri>();
        _service.Popup = (_, cancellationToken) => popup.Task.WaitAsync(cancellationToken);
        var picking = session.AuthorizeAsync(DrivePick.Files);
        Assert.Equal("a", await session.AccessTokenAsync(Token));
        Assert.Equal("octo@example.com", await session.AccountAsync());

        switch (how)
        {
            case "declined":
                popup.SetResult(FakeAuthService.Back(_service.Popups[0], "access_denied"));
                break;
            case "closed":
                popup.SetException(new OperationCanceledException());
                break;
            case "failed":
                popup.SetResult(FakeAuthService.Back(_service.Popups[0], "server_error"));
                break;
            default:
                session.CancelAuthorization();
                break;
        }

        Assert.Equal((DriveAuthorizationStatus)status, (await picking).Status);
        Assert.Equal(DriveConnection.Connected, await session.ConnectionAsync());
        // A popup closed before it reported back may have signed in with another account all the same.
        Assert.Equal(isSameSignIn ? "octo@example.com" : null, await session.AccountAsync());
        Assert.Equal(isSameSignIn ? "octo@example.com" : string.Empty, Account);
        Assert.Equal(isSameSignIn ? "a" : "b", await session.AccessTokenAsync(Token));
    }

    [Fact(DisplayName = "In Safari, reloading the page during a pick shows no account, as the popup may have signed in with another one")]
    public async Task ReloadsDuringPopupPick()
    {
        Connected("octo@example.com");
        _service.Token("b", minutes: 60);
        _service.Popup = (_, _) => new TaskCompletionSource<Uri>().Task;
        using var session = Session(picksInPopup: true);
        _ = session.AuthorizeAsync(DrivePick.Files);

        using var later = Session(picksInPopup: true);
        await later.StartAsync();

        Assert.Equal(DriveConnection.Connected, await later.ConnectionAsync());
        Assert.Null(await later.AccountAsync());
        Assert.True(later.LacksAccount);
    }

    [Fact(DisplayName = "In Safari, stopping a pick while the new token is on its way leaves the user connected, with the account to be read again")]
    public async Task StopsPopupPickLate()
    {
        Connected("octo@example.com");
        var held = _service.Held = new TaskCompletionSource<(HttpStatusCode, string)>();
        _service.Popup = (address, _) => Task.FromResult(FakeAuthService.Back(address, picked: "f1"));
        using var session = Session(picksInPopup: true);
        var picking = session.AuthorizeAsync(DrivePick.Files);

        session.CancelAuthorization();
        Assert.Equal(DriveAuthorizationStatus.Cancelled, (await picking).Status);
        held.SetResult((HttpStatusCode.OK, "{\"access_token\":\"b\",\"expires_at\":99999999999}"));

        Assert.Equal("b", await session.AccessTokenAsync(Token));
        Assert.Equal(DriveConnection.Connected, await session.ConnectionAsync());
        Assert.True(session.LacksAccount);
        Assert.Single(_service.Posts);
    }

    [Fact(DisplayName = "Picking with a connection that stopped working says to try again, which then opens the popup")]
    public async Task PicksAfterRunningOut()
    {
        Connected("octo@example.com");
        _service.SignInNeeded().SignInNeeded().Token("a", minutes: 60);
        using var session = Session();

        var failed = await session.AuthorizeAsync(DrivePick.Files);

        Assert.Equal(DriveAuthorizationStatus.Failed, failed.Status);
        Assert.Equal(Loc.T(nameof(Strings.Drive_RanOut)), failed.Error);
        Assert.Empty(_service.Popups);
        Assert.Equal(DriveConnection.ReconnectNeeded, await session.ConnectionAsync());
        Assert.Equal(DriveAuthorizationStatus.Authorized, (await session.AuthorizeAsync(DrivePick.Files)).Status);
        Assert.Single(_service.Popups);
    }

    [Fact(DisplayName = "A sign-in the service no longer has needs reconnecting and keeps the account; reconnecting may choose another one")]
    public async Task RunsOut()
    {
        Connected("octo@example.com");
        _service.SignInNeeded().SignInNeeded().Token("a", minutes: 60);
        using var session = Session();
        var changes = 0;
        session.Changed += (_, _) => changes++;

        var ex = await Assert.ThrowsAsync<DriveException>(() => session.AccessTokenAsync(Token));

        Assert.Equal(DriveFailure.ReconnectNeeded, ex.Failure);
        Assert.Equal(1, changes);
        Assert.Equal(DriveConnection.ReconnectNeeded, await session.ConnectionAsync());
        Assert.Equal("octo@example.com", await session.AccountAsync());

        await session.AuthorizeAsync(DrivePick.None);
        Assert.Equal(DriveConnection.Connected, await session.ConnectionAsync());
        Assert.Null(await session.AccountAsync());
    }

    [Fact(DisplayName = "A service that cannot be reached leaves Google Drive connected")]
    public async Task Offline()
    {
        Connected("octo@example.com");
        _service.Unreachable();
        using var session = Session();

        var ex = await Assert.ThrowsAsync<DriveException>(() => session.AccessTokenAsync(Token));

        Assert.Equal(DriveFailure.Other, ex.Failure);
        Assert.Equal(DriveConnection.Connected, await session.ConnectionAsync());
    }

    [Fact(DisplayName = "A token Drive refuses is replaced; when the service has none, the user reconnects")]
    public async Task Refused()
    {
        _service.Token("a", minutes: 60).Token("b", minutes: 60).SignInNeeded();
        using var session = Session();
        await session.AuthorizeAsync(DrivePick.None);

        Assert.Equal("b", await session.AccessTokenAsync(Token, refused: "a"));
        var ex = await Assert.ThrowsAsync<DriveException>(() => session.AccessTokenAsync(Token, refused: "b"));

        Assert.Equal(DriveFailure.ReconnectNeeded, ex.Failure);
        Assert.Equal(DriveConnection.ReconnectNeeded, await session.ConnectionAsync());
    }

    [Fact(DisplayName = "Disconnecting forgets the account and tells the service, for Google only")]
    public async Task Disconnects()
    {
        Connected("octo@example.com");
        _service.Storage.Set(WebSignInProvider.GitHub.MarkKey, WebSignIn.ConnectedPrefix + "1");
        _service.Answer(HttpStatusCode.OK, """{"revoked":false}""");
        using var session = Session();

        await session.DisconnectAsync();

        Assert.Equal(DriveConnection.NotConnected, await session.ConnectionAsync());
        Assert.Null(await session.AccountAsync());
        Assert.Equal(["/google/signout {}"], _service.Posts);
        Assert.Equal(WebSignInProvider.GitHub.MarkKey, Assert.Single(_service.Storage).Key);
    }

    [Fact(DisplayName = "Cancelling closes the popup and leaves Google Drive as it was")]
    public async Task Cancels()
    {
        _service.Popup = async (_, cancellationToken) =>
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException();
        };
        using var session = Session();
        var connecting = session.AuthorizeAsync(DrivePick.Files);
        Assert.True(session.IsAuthorizing);
        Assert.Equal(DriveAuthorizationStatus.Cancelled, (await session.AuthorizeAsync(DrivePick.Folder)).Status);

        session.CancelAuthorization();

        Assert.Equal(DriveAuthorizationStatus.Cancelled, (await connecting).Status);
        Assert.False(session.IsAuthorizing);
        Assert.Equal(DriveConnection.NotConnected, await session.ConnectionAsync());
    }

    [Fact(DisplayName = "Cancelling while the token is on its way ends at once and signs out again, so nothing is connected")]
    public async Task CancelsLate()
    {
        var held = _service.Held = new TaskCompletionSource<(HttpStatusCode, string)>();
        _service.Answer(HttpStatusCode.OK, """{"revoked":false}""");
        using var session = Session();
        var connecting = session.AuthorizeAsync(DrivePick.None);

        session.CancelAuthorization();
        Assert.Equal(DriveAuthorizationStatus.Cancelled, (await connecting).Status);
        Assert.Equal(DriveConnection.NotConnected, await session.ConnectionAsync());

        held.SetResult((HttpStatusCode.OK, """{"access_token":"a","expires_at":99999999999}"""));
        for (var i = 0; i < 400 && _service.Storage.Get(MarkKey) is not null; i++)
        {
            await Task.Delay(5, Token);
        }
        Assert.Null(_service.Storage.Get(MarkKey));
        Assert.Equal("/google/signout {}", _service.Posts[^1]);
        Assert.Equal(DriveConnection.NotConnected, await session.ConnectionAsync());
    }

    [Fact(DisplayName = "Another tab disconnecting while the token is on its way ends connecting as cancelled, with nothing to reconnect")]
    public async Task OtherTabDisconnects()
    {
        var held = _service.Held = new TaskCompletionSource<(HttpStatusCode, string)>();
        _service.Answer(HttpStatusCode.OK, """{"revoked":false}""");
        using var here = Session();
        using var other = Session();
        var connecting = here.AuthorizeAsync(DrivePick.None);

        await other.DisconnectAsync();
        held.SetResult((HttpStatusCode.OK, """{"access_token":"a","expires_at":99999999999}"""));

        Assert.Equal(DriveAuthorizationStatus.Cancelled, (await connecting).Status);
        Assert.Equal(DriveConnection.NotConnected, await here.ConnectionAsync());
    }

    [Fact(DisplayName = "A sign-in adopted while the user opens and closes another popup does not show the earlier account")]
    public async Task AdoptsWhileConnecting()
    {
        _service.Storage.Set(DriveWebSession.AccountKey, "earlier@example.com");
        _service.Storage.Set(MarkKey, WebSignIn.Connecting);
        var held = _service.Held = new TaskCompletionSource<(HttpStatusCode, string)>();
        var popup = new TaskCompletionSource<Uri>();
        _service.Popup = (_, _) => popup.Task;
        using var session = Session();
        var starting = session.StartAsync();
        var connecting = session.AuthorizeAsync(DrivePick.None);

        held.SetResult((HttpStatusCode.OK, """{"access_token":"b","expires_at":99999999999}"""));
        await starting;
        popup.SetException(new OperationCanceledException());

        Assert.Equal(DriveAuthorizationStatus.Cancelled, (await connecting).Status);
        Assert.Equal(DriveConnection.Connected, await session.ConnectionAsync());
        Assert.Null(await session.AccountAsync());
        Assert.True(session.LacksAccount);
    }

    [Fact(DisplayName = "A popup that fails says why, and one the user declines ends as cancelled")]
    public async Task PopupFailures()
    {
        using var session = Session();
        _service.Popup = (address, _) => Task.FromResult(FakeAuthService.Back(address, "server_error"));
        var failed = await session.AuthorizeAsync(DrivePick.None);
        Assert.Equal(DriveAuthorizationStatus.Failed, failed.Status);
        Assert.Equal(Loc.T(nameof(Strings.SignIn_ServiceUnavailable)), failed.Error);

        _service.Popup = (address, _) => Task.FromResult(FakeAuthService.Back(address, "access_denied"));
        Assert.Equal(DriveAuthorizationStatus.Cancelled, (await session.AuthorizeAsync(DrivePick.None)).Status);
        Assert.Equal(DriveConnection.NotConnected, await session.ConnectionAsync());
    }

    [Fact(DisplayName = "The token an earlier version kept is removed at start, and its account needs reconnecting")]
    public async Task RemovesEarlierToken()
    {
        _credentials.Set(DriveApp.CredentialAccount, new DriveToken("a", _time.GetUtcNow().AddMinutes(30), null, null, "octo@example.com").Serialize());
        using var session = Session();

        await session.StartAsync();

        Assert.Null(_credentials.Get(DriveApp.CredentialAccount));
        Assert.Equal(DriveConnection.ReconnectNeeded, await session.ConnectionAsync());
        Assert.Equal("octo@example.com", await session.AccountAsync());
        Assert.Empty(_service.Posts);
    }

    [Fact(DisplayName = "The account is not kept in the browser while the user does not let sign-ins be kept, and is shown until the page closes")]
    public async Task AccountNotKept()
    {
        _service.Token("a", minutes: 60);
        using var session = Session();
        await session.AuthorizeAsync(DrivePick.None);
        await session.SetAccountAsync("octo@example.com");

        _service.Keeps = false;
        await session.KeepChangedAsync();
        Assert.Equal(string.Empty, Account);
        Assert.Equal("octo@example.com", await session.AccountAsync());
        Assert.Equal("""/google/token {"keep":false}""", _service.Posts[^1]);

        using var later = Session();
        Assert.Equal(DriveConnection.Connected, await later.ConnectionAsync());
        Assert.Null(await later.AccountAsync());

        _service.Keeps = true;
        await session.KeepChangedAsync();
        Assert.Equal("octo@example.com", Account);
    }

    [Fact(DisplayName = "A sign-in finished while the page was reloaded is used by the next run, with no account of an earlier one")]
    public async Task AdoptsSignIn()
    {
        _service.Storage.Set(DriveWebSession.AccountKey, "earlier@example.com");
        _service.Storage.Set(MarkKey, WebSignIn.Connecting);
        _service.Token("a", minutes: 60);
        using var session = Session();

        await session.StartAsync();

        Assert.Equal(DriveConnection.Connected, await session.ConnectionAsync());
        Assert.Null(await session.AccountAsync());
        Assert.Equal("a", await session.AccessTokenAsync(Token));
    }

    private void Connected(string account)
    {
        _service.Storage.Set(MarkKey, WebSignIn.ConnectedPrefix + "1");
        _service.Storage.Set(DriveWebSession.AccountKey, account);
    }

    private DriveWebSession Session(bool picksInPopup = false) => new(
        _service.SignIn(WebSignInProvider.GoogleDrive),
        _service.Storage,
        () => _service.Keeps,
        Task.FromResult<ICredentialStore>(_credentials),
        (token, pick, cancellationToken) =>
        {
            _pickers.Add((token, pick));
            return _pick(cancellationToken);
        },
        picksInPopup);
}
