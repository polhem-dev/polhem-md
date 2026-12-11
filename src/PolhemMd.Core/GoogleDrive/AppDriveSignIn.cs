using Polhem.OAuth2;

namespace PolhemMd.GoogleDrive;

/// <summary>
/// Asks Google for access to Drive from a mobile app with <see cref="AppOAuth2Client"/>: the system's browser session,
/// a redirect to the client's own URI scheme, and PKCE, with no client secret.
/// </summary>
/// <param name="http">The client for the token endpoint.</param>
/// <param name="clientId">The ID of the app's OAuth client for the platform, such as <see cref="DriveApp.IosClientId"/>.</param>
/// <param name="authenticate">
/// Opens the authorization page in the system's browser session and returns the address Google sent the user back to,
/// or throws <see cref="OperationCanceledException"/> when the user closed it.
/// </param>
internal sealed class AppDriveSignIn(HttpClient http, string clientId, Func<Uri, Uri, CancellationToken, Task<Uri>> authenticate) : IDriveSignIn
{
    /// <summary>
    /// Where Google sends the user back: the client ID's reversed form as the scheme, which Google registers for an iOS
    /// client.
    /// </summary>
    public string RedirectUri { get; } = DriveApp.ReversedClientScheme(clientId) + ":/oauth2redirect";

    public async Task<DriveAuthorization> AuthorizeAsync(DrivePick pick, CancellationToken cancellationToken)
    {
        var client = new AppOAuth2Client(DriveOAuth.Options(pick, clientId, null, RedirectUri), authenticate, http);
        TokenAuthorizationResult result;
        try
        {
            result = await client.AuthorizeAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Boundary: the browser session is the platform's, and how it fails to open is not listed. Nothing reached
            // Google, and the user is told what went wrong.
            return DriveAuthorization.Failed(ex.Message);
        }
        return DriveOAuth.ToAuthorization(result);
    }

    public Task<TokenResponse> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var client = new AppOAuth2Client(DriveOAuth.Options(DrivePick.None, clientId, null, RedirectUri), authenticate, http);
        return DriveOAuth.RefreshAsync(() => client.RefreshTokenAsync(refreshToken, cancellationToken), cancellationToken);
    }
}
