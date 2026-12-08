using System.Net;
using System.Web;
using PolhemMd.GoogleDrive;

namespace PolhemMd.UnitTests.GoogleDrive;

/// <summary>
/// The authorization through Polhem.OAuth2's loopback client, with the browser replaced: it either sends the redirect
/// Google would, or does nothing, as a user who never comes back. The token endpoint is <see cref="FakeDrive"/>.
/// </summary>
public sealed class DriveSignInTests : IDisposable
{
    private const string Tokens = """{"access_token":"a","expires_in":3599,"refresh_token":"r","refresh_token_expires_in":604799,"token_type":"Bearer","scope":"https://www.googleapis.com/auth/drive.file"}""";

    private readonly FakeDrive _google = new();
    private readonly List<Uri> _opened = [];

    public void Dispose() => _google.Dispose();

    [Fact(DisplayName = "Picking asks for drive.file alone, with the picker's parameters and no folder, and returns the picked files with the tokens")]
    public async Task Picks()
    {
        _google.On("POST token", Tokens);
        var signIn = SignIn(query => $"code=c&state={query["state"]}&picked_file_ids=f1,f2");

        var authorization = await signIn.AuthorizeAsync(DrivePick.Files, TestContext.Current.CancellationToken);

        Assert.Equal(DriveAuthorizationStatus.Authorized, authorization.Status);
        Assert.Equal(["f1", "f2"], authorization.PickedFileIds);
        Assert.Equal("a", authorization.Token!.AccessToken);
        var query = HttpUtility.ParseQueryString(Assert.Single(_opened).Query);
        Assert.Equal(DriveApp.Scope, query["scope"]);
        Assert.Equal(DriveApp.ClientId, query["client_id"]);
        Assert.Equal("offline", query["access_type"]);
        Assert.Equal("consent", query["prompt"]);
        Assert.Equal("true", query["trigger_onepick"]);
        Assert.Equal("true", query["allow_multiple"]);
        Assert.Equal("text/markdown", query["mimetypes"]);
        Assert.Null(query["allow_folder_selection"]);
        Assert.Null(query["file_ids"]);
        Assert.Equal("S256", query["code_challenge_method"]);
        Assert.StartsWith("http://127.0.0.1:", query["redirect_uri"], StringComparison.Ordinal);
    }

    [Fact(DisplayName = "Connecting without picking asks for drive.file alone and no picker")]
    public async Task Connects()
    {
        _google.On("POST token", Tokens);
        var signIn = SignIn(query => $"code=c&state={query["state"]}");

        var authorization = await signIn.AuthorizeAsync(DrivePick.None, TestContext.Current.CancellationToken);

        Assert.Equal(DriveAuthorizationStatus.Authorized, authorization.Status);
        Assert.Empty(authorization.PickedFileIds);
        var query = HttpUtility.ParseQueryString(Assert.Single(_opened).Query);
        Assert.Equal(DriveApp.Scope, query["scope"]);
        Assert.Null(query["trigger_onepick"]);
    }

    [Theory(DisplayName = "Picking a folder, or files and folders, lets the picker select folders, and only files may be several")]
    [InlineData(nameof(DrivePick.Folder), null, DriveApp.FolderMimeType)]
    [InlineData(nameof(DrivePick.FilesAndFolders), "true", "text/markdown," + DriveApp.FolderMimeType)]
    public async Task PicksFolders(string pick, string? multiple, string mimeTypes)
    {
        _google.On("POST token", Tokens);
        var signIn = SignIn(query => $"code=c&state={query["state"]}&picked_file_ids=d1");

        var authorization = await signIn.AuthorizeAsync(Enum.Parse<DrivePick>(pick), TestContext.Current.CancellationToken);

        Assert.Equal(["d1"], authorization.PickedFileIds);
        var query = HttpUtility.ParseQueryString(Assert.Single(_opened).Query);
        Assert.Equal("true", query["trigger_onepick"]);
        Assert.Equal("true", query["allow_folder_selection"]);
        Assert.Equal(multiple, query["allow_multiple"]);
        Assert.Equal(mimeTypes, query["mimetypes"]);
        Assert.Null(query["file_ids"]);
    }

    [Fact(DisplayName = "Cancelling on Google's page ends the authorization as cancelled, with the browser opened once")]
    public async Task Denied()
    {
        var signIn = SignIn(query => $"error=access_denied&state={query["state"]}");

        var authorization = await signIn.AuthorizeAsync(DrivePick.Files, TestContext.Current.CancellationToken);

        Assert.Equal(DriveAuthorizationStatus.Cancelled, authorization.Status);
        Assert.Single(_opened);
        Assert.Empty(_google.Requests);
    }

    [Fact(DisplayName = "No redirect in time ends the authorization as cancelled, with the browser opened once")]
    public async Task TimesOut()
    {
        var signIn = SignIn(redirect: null);
        signIn.Timeout = TimeSpan.FromMilliseconds(300);

        var authorization = await signIn.AuthorizeAsync(DrivePick.Files, TestContext.Current.CancellationToken);

        Assert.Equal(DriveAuthorizationStatus.Cancelled, authorization.Status);
        Assert.Single(_opened);
    }

    [Fact(DisplayName = "Stopping a waiting authorization ends it as cancelled, with the browser opened once")]
    public async Task Stops()
    {
        using var cancel = new CancellationTokenSource();
        var signIn = SignIn(redirect: null);

        var waiting = signIn.AuthorizeAsync(DrivePick.None, cancel.Token);
        await cancel.CancelAsync();

        Assert.Equal(DriveAuthorizationStatus.Cancelled, (await waiting).Status);
        Assert.Single(_opened);
    }

    [Fact(DisplayName = "A browser that cannot be opened fails the authorization without trying again")]
    public async Task NoBrowser()
    {
        var signIn = new DriveSignIn(new HttpClient(_google, disposeHandler: false), "secret", uri =>
        {
            _opened.Add(uri);
            throw new System.ComponentModel.Win32Exception("No browser.");
        });

        var authorization = await signIn.AuthorizeAsync(DrivePick.None, TestContext.Current.CancellationToken);

        Assert.Equal(DriveAuthorizationStatus.Failed, authorization.Status);
        Assert.Single(_opened);
    }

    [Fact(DisplayName = "A refresh token Google no longer takes asks the user to reconnect, and opens no browser")]
    public async Task RefreshRefused()
    {
        _google.On("POST token", HttpStatusCode.BadRequest, """{"error":"invalid_grant","error_description":"Token has been expired or revoked."}""");
        var signIn = SignIn(redirect: null);

        var ex = await Assert.ThrowsAsync<DriveException>(() => signIn.RefreshAsync("r", TestContext.Current.CancellationToken));

        Assert.Equal(DriveFailure.ReconnectNeeded, ex.Failure);
        Assert.Empty(_opened);
    }

    [Fact(DisplayName = "A refresh Google fails another way leaves the connection to try again")]
    public async Task RefreshFails()
    {
        _google.On("POST token", HttpStatusCode.InternalServerError, """{"error":"internal_failure"}""");
        var signIn = SignIn(redirect: null);

        var ex = await Assert.ThrowsAsync<DriveException>(() => signIn.RefreshAsync("r", TestContext.Current.CancellationToken));

        Assert.Equal(DriveFailure.Other, ex.Failure);
    }

    [Fact(DisplayName = "A refresh sends the client's secret and gives a new access token")]
    public async Task Refreshes()
    {
        _google.On("POST token", """{"access_token":"b","expires_in":3599,"token_type":"Bearer"}""");
        var signIn = SignIn(redirect: null);

        var response = await signIn.RefreshAsync("r", TestContext.Current.CancellationToken);

        Assert.Equal("b", response.AccessToken);
        var form = HttpUtility.ParseQueryString(System.Text.Encoding.UTF8.GetString(Assert.Single(_google.Requests).Body!));
        Assert.Equal("refresh_token", form["grant_type"]);
        Assert.Equal("r", form["refresh_token"]);
    }

    /// <summary>A sign-in whose browser sends the redirect <paramref name="redirect"/> makes of the page's query, or none.</summary>
    private DriveSignIn SignIn(Func<System.Collections.Specialized.NameValueCollection, string>? redirect) =>
        new(new HttpClient(_google, disposeHandler: false), "secret", uri =>
        {
            _opened.Add(uri);
            if (redirect is not null)
            {
                var query = HttpUtility.ParseQueryString(uri.Query);
                var callback = $"{query["redirect_uri"]}?{redirect(query)}";
                // The loopback client waits for the redirect only after this returns, so the browser answers on its own.
                _ = Task.Run(async () =>
                {
                    using var browser = new HttpClient();
                    using var _ = await browser.GetAsync(new Uri(callback));
                });
            }
            return Task.CompletedTask;
        });
}
