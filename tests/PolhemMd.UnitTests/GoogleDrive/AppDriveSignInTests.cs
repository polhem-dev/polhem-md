using System.Net;
using System.Web;
using PolhemMd.GoogleDrive;

namespace PolhemMd.UnitTests.GoogleDrive;

/// <summary>
/// The authorization of a mobile app through Polhem.OAuth2's app client, with the system's browser session replaced: it
/// returns the redirect Google would, or throws as a session the user closed. The token endpoint is
/// <see cref="FakeDrive"/>.
/// </summary>
public sealed class AppDriveSignInTests : IDisposable
{
    private const string ClientId = "123-abc.apps.googleusercontent.com";
    private const string Tokens = """{"access_token":"a","expires_in":3599,"refresh_token":"r","token_type":"Bearer","scope":"https://www.googleapis.com/auth/drive.file"}""";

    private readonly FakeDrive _google = new();
    private readonly List<(Uri Address, Uri Redirect)> _opened = [];

    public void Dispose() => _google.Dispose();

    [Fact(DisplayName = "The redirect goes to the reversed client ID's scheme, which Google registers for an iOS client")]
    public void RedirectsToReversedClientId()
    {
        var signIn = SignIn(redirect: null);

        Assert.Equal("com.googleusercontent.apps.123-abc:/oauth2redirect", signIn.RedirectUri);
    }

    [Fact(DisplayName = "Picking opens the session at the redirect's scheme, with the picker's parameters, and returns the picked files with the tokens")]
    public async Task Picks()
    {
        _google.On("POST token", Tokens);
        var signIn = SignIn(query => $"code=c&state={query["state"]}&picked_file_ids=d1");

        var authorization = await signIn.AuthorizeAsync(DrivePick.Folder, TestContext.Current.CancellationToken);

        Assert.Equal(DriveAuthorizationStatus.Authorized, authorization.Status);
        Assert.Equal(["d1"], authorization.PickedFileIds);
        Assert.Equal("a", authorization.Token!.AccessToken);
        var (address, redirect) = Assert.Single(_opened);
        Assert.Equal(signIn.RedirectUri, redirect.OriginalString);
        var query = HttpUtility.ParseQueryString(address.Query);
        Assert.Equal(ClientId, query["client_id"]);
        Assert.Equal(signIn.RedirectUri, query["redirect_uri"]);
        Assert.Equal(DriveApp.Scope, query["scope"]);
        Assert.Equal("true", query["trigger_onepick"]);
        Assert.Equal("true", query["allow_folder_selection"]);
        Assert.Equal("S256", query["code_challenge_method"]);
    }

    [Fact(DisplayName = "The code is exchanged with no client secret, since an iOS client has none")]
    public async Task SendsNoSecret()
    {
        _google.On("POST token", Tokens);
        var signIn = SignIn(query => $"code=c&state={query["state"]}");

        await signIn.AuthorizeAsync(DrivePick.None, TestContext.Current.CancellationToken);

        var form = HttpUtility.ParseQueryString(System.Text.Encoding.UTF8.GetString(Assert.Single(_google.Requests).Body!));
        Assert.Equal("authorization_code", form["grant_type"]);
        Assert.Equal(signIn.RedirectUri, form["redirect_uri"]);
        Assert.NotNull(form["code_verifier"]);
        Assert.Null(form["client_secret"]);
    }

    [Fact(DisplayName = "Cancelling on Google's page ends the authorization as cancelled")]
    public async Task Denied()
    {
        var signIn = SignIn(query => $"error=access_denied&state={query["state"]}");

        var authorization = await signIn.AuthorizeAsync(DrivePick.Files, TestContext.Current.CancellationToken);

        Assert.Equal(DriveAuthorizationStatus.Cancelled, authorization.Status);
        Assert.Empty(_google.Requests);
    }

    [Fact(DisplayName = "Closing the browser session ends the authorization as cancelled")]
    public async Task Closed()
    {
        var signIn = new AppDriveSignIn(new HttpClient(_google, disposeHandler: false), ClientId,
            (address, redirect, _) =>
            {
                _opened.Add((address, redirect));
                throw new OperationCanceledException();
            });

        var authorization = await signIn.AuthorizeAsync(DrivePick.Files, TestContext.Current.CancellationToken);

        Assert.Equal(DriveAuthorizationStatus.Cancelled, authorization.Status);
        Assert.Single(_opened);
    }

    [Fact(DisplayName = "A browser session that cannot start fails the authorization")]
    public async Task NoSession()
    {
        var signIn = new AppDriveSignIn(new HttpClient(_google, disposeHandler: false), ClientId,
            (_, _, _) => throw new InvalidOperationException("No session."));

        var authorization = await signIn.AuthorizeAsync(DrivePick.None, TestContext.Current.CancellationToken);

        Assert.Equal(DriveAuthorizationStatus.Failed, authorization.Status);
        Assert.Empty(_google.Requests);
    }

    [Fact(DisplayName = "A refresh sends no client secret and opens no browser session")]
    public async Task Refreshes()
    {
        _google.On("POST token", """{"access_token":"b","expires_in":3599,"token_type":"Bearer"}""");
        var signIn = SignIn(redirect: null);

        var response = await signIn.RefreshAsync("r", TestContext.Current.CancellationToken);

        Assert.Equal("b", response.AccessToken);
        var form = HttpUtility.ParseQueryString(System.Text.Encoding.UTF8.GetString(Assert.Single(_google.Requests).Body!));
        Assert.Equal("refresh_token", form["grant_type"]);
        Assert.Equal(ClientId, form["client_id"]);
        Assert.Null(form["client_secret"]);
        Assert.Empty(_opened);
    }

    [Fact(DisplayName = "A refresh token Google no longer takes asks the user to reconnect")]
    public async Task RefreshRefused()
    {
        _google.On("POST token", HttpStatusCode.BadRequest, """{"error":"invalid_grant"}""");
        var signIn = SignIn(redirect: null);

        var ex = await Assert.ThrowsAsync<DriveException>(() => signIn.RefreshAsync("r", TestContext.Current.CancellationToken));

        Assert.Equal(DriveFailure.ReconnectNeeded, ex.Failure);
    }

    /// <summary>A sign-in whose browser session returns the redirect <paramref name="redirect"/> makes of the page's query.</summary>
    private AppDriveSignIn SignIn(Func<System.Collections.Specialized.NameValueCollection, string>? redirect) =>
        new(new HttpClient(_google, disposeHandler: false), ClientId, (address, back, _) =>
        {
            _opened.Add((address, back));
            if (redirect is null)
            {
                throw new OperationCanceledException();
            }
            var query = HttpUtility.ParseQueryString(address.Query);
            return Task.FromResult(new Uri($"{back.OriginalString}?{redirect(query)}"));
        });
}
