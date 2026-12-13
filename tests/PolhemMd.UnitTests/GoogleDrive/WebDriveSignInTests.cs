using System.Web;
using PolhemMd.GoogleDrive;

namespace PolhemMd.UnitTests.GoogleDrive;

/// <summary>
/// The authorization of the app in the browser through Polhem.OAuth2's implicit grant, with the popup replaced: it returns
/// the redirect Google would, with the token in the fragment, or throws as a popup the user closed. The picker is
/// replaced too.
/// </summary>
public sealed class WebDriveSignInTests
{
    private const string Redirect = "https://md.polhem.dev/app/_content/Polhem.OAuth2.Wasm/callback.html";

    private readonly List<Uri> _opened = [];
    private readonly List<(string Token, DrivePick Pick)> _picked = [];

    [Fact(DisplayName = "Connecting asks for an access token for drive.file from the Web client, with no offline access, no consent each time and no picker")]
    public async Task Connects()
    {
        var signIn = SignIn(Granted, picked: null);

        var authorization = await signIn.AuthorizeAsync(DrivePick.None, TestContext.Current.CancellationToken);

        Assert.Equal(DriveAuthorizationStatus.Authorized, authorization.Status);
        Assert.Equal("a", authorization.Token!.AccessToken);
        Assert.Null(authorization.Token.RefreshToken);
        Assert.Empty(_picked);
        var query = HttpUtility.ParseQueryString(Assert.Single(_opened).Query);
        Assert.Equal("token", query["response_type"]);
        Assert.Equal(DriveApp.WebClientId, query["client_id"]);
        Assert.Equal(Redirect, query["redirect_uri"]);
        Assert.Equal(DriveApp.Scope, query["scope"]);
        Assert.Null(query["access_type"]);
        Assert.Null(query["prompt"]);
        Assert.Null(query["trigger_onepick"]);
    }

    [Fact(DisplayName = "Picking shows the picker with the new access token and returns what was picked with the token")]
    public async Task Picks()
    {
        var signIn = SignIn(Granted, picked: ["d1", "d2"]);

        var authorization = await signIn.AuthorizeAsync(DrivePick.FilesAndFolders, TestContext.Current.CancellationToken);

        Assert.Equal(DriveAuthorizationStatus.Authorized, authorization.Status);
        Assert.Equal(["d1", "d2"], authorization.PickedFileIds);
        Assert.Equal("a", authorization.Token!.AccessToken);
        Assert.Equal(("a", DrivePick.FilesAndFolders), Assert.Single(_picked));
    }

    [Fact(DisplayName = "Closing the picker without picking ends the authorization as cancelled")]
    public async Task PickedNothing()
    {
        var signIn = SignIn(Granted, picked: null);

        var authorization = await signIn.AuthorizeAsync(DrivePick.Files, TestContext.Current.CancellationToken);

        Assert.Equal(DriveAuthorizationStatus.Cancelled, authorization.Status);
        Assert.Single(_picked);
    }

    [Fact(DisplayName = "A picker that does not load fails the authorization")]
    public async Task PickerFails()
    {
        var signIn = new WebDriveSignIn(Redirect, Popup(Granted), (_, _, _) => throw new InvalidOperationException("No key."));

        var authorization = await signIn.AuthorizeAsync(DrivePick.Files, TestContext.Current.CancellationToken);

        Assert.Equal(DriveAuthorizationStatus.Failed, authorization.Status);
        Assert.Equal("No key.", authorization.Error);
    }

    [Fact(DisplayName = "Cancelling on Google's page ends the authorization as cancelled, with no picker")]
    public async Task Denied()
    {
        var signIn = SignIn(state => $"error=access_denied&state={state}", picked: ["d1"]);

        var authorization = await signIn.AuthorizeAsync(DrivePick.Files, TestContext.Current.CancellationToken);

        Assert.Equal(DriveAuthorizationStatus.Cancelled, authorization.Status);
        Assert.Empty(_picked);
    }

    [Fact(DisplayName = "Closing the popup ends the authorization as cancelled")]
    public async Task Closed()
    {
        var signIn = SignIn(fragment: null, picked: null);

        var authorization = await signIn.AuthorizeAsync(DrivePick.None, TestContext.Current.CancellationToken);

        Assert.Equal(DriveAuthorizationStatus.Cancelled, authorization.Status);
    }

    [Fact(DisplayName = "A popup the browser blocks fails the authorization")]
    public async Task Blocked()
    {
        var signIn = new WebDriveSignIn(Redirect, (_, _, _) => throw new InvalidOperationException("Blocked."), (_, _, _) => Task.FromResult<IReadOnlyList<string>?>(null));

        var authorization = await signIn.AuthorizeAsync(DrivePick.None, TestContext.Current.CancellationToken);

        Assert.Equal(DriveAuthorizationStatus.Failed, authorization.Status);
    }

    [Fact(DisplayName = "A refresh asks the user to reconnect, since the browser has no refresh token, and opens no popup")]
    public async Task NoRefresh()
    {
        var signIn = SignIn(Granted, picked: null);

        var ex = await Assert.ThrowsAsync<DriveException>(() => signIn.RefreshAsync("r", TestContext.Current.CancellationToken));

        Assert.Equal(DriveFailure.ReconnectNeeded, ex.Failure);
        Assert.Empty(_opened);
    }

    [Fact(DisplayName = "Picking with a token the app holds shows the picker alone, with no popup, and returns no token")]
    public async Task PicksWithHeldToken()
    {
        var signIn = SignIn(Granted, picked: ["d1"]);

        var authorization = await signIn.PickAsync("held", DrivePick.Folder, TestContext.Current.CancellationToken);

        Assert.Equal(DriveAuthorizationStatus.Authorized, authorization.Status);
        Assert.Equal(["d1"], authorization.PickedFileIds);
        Assert.Null(authorization.Token);
        Assert.Equal(("held", DrivePick.Folder), Assert.Single(_picked));
        Assert.Empty(_opened);
    }

    private static string Granted(string state) =>
        $"access_token=a&token_type=Bearer&expires_in=3599&scope={Uri.EscapeDataString(DriveApp.Scope)}&state={state}";

    /// <summary>
    /// A sign-in whose popup returns the redirect with the fragment <paramref name="fragment"/> makes of the request's
    /// state, or is closed when it is <see langword="null"/>, and whose picker returns <paramref name="picked"/>.
    /// </summary>
    private WebDriveSignIn SignIn(Func<string, string>? fragment, IReadOnlyList<string>? picked) =>
        new(Redirect, Popup(fragment), (token, pick, _) =>
        {
            _picked.Add((token, pick));
            return Task.FromResult(picked);
        });

    private Func<Uri, Uri, CancellationToken, Task<Uri>> Popup(Func<string, string>? fragment) => (address, back, _) =>
    {
        _opened.Add(address);
        if (fragment is null)
        {
            throw new OperationCanceledException();
        }
        var state = HttpUtility.ParseQueryString(address.Query)["state"]!;
        return Task.FromResult(new Uri($"{back.OriginalString}#{fragment(state)}"));
    };
}
