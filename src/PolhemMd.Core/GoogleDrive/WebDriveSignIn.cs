using Polhem.OAuth2;

namespace PolhemMd.GoogleDrive;

/// <summary>
/// Asks Google for access to Drive from the app in the browser, which has no server: Polhem.OAuth2's implicit grant in a
/// popup gives an access token, and Google Picker on the same page picks the files (polhem-dev/polhem-md#242).
/// </summary>
/// <remarks>
/// Google's Web application client refuses a code exchange without its secret, and everything the page carries is public,
/// so the browser gets the access token alone. Google gives no refresh token there: when the token runs out, after an hour,
/// the user connects again, and Google asks for no consent while the grant stands.
/// </remarks>
/// <param name="redirectUri">The callback page of Polhem.OAuth2.Wasm on the app's origin, which the Web client registers.</param>
/// <param name="authenticate">
/// Opens the authorization page in a popup and returns the address Google sent it back to, or throws
/// <see cref="OperationCanceledException"/> when the user closed it.
/// </param>
/// <param name="showPicker">
/// Shows Google Picker with the access token, offering what the pick says, and returns the IDs picked, or
/// <see langword="null"/> when the user picked nothing.
/// </param>
internal sealed class WebDriveSignIn(
    string redirectUri,
    Func<Uri, Uri, CancellationToken, Task<Uri>> authenticate,
    Func<string, DrivePick, CancellationToken, Task<IReadOnlyList<string>?>> showPicker) : IDriveSignIn, IDrivePicker
{
    public string RedirectUri => redirectUri;

    public async Task<DriveAuthorization> AuthorizeAsync(DrivePick pick, CancellationToken cancellationToken)
    {
        var client = new AppOAuth2Client(Options(), authenticate);
        TokenAuthorizationResult result;
        try
        {
            result = await client.AuthorizeImplicitAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Boundary: the popup is the browser's, and how it fails to open is not listed. Nothing reached Google, and
            // the user is told what went wrong.
            return DriveAuthorization.Failed(ex.Message);
        }
        var authorization = DriveOAuth.ToAuthorization(result);
        if (authorization.Token is not { } token || pick == DrivePick.None)
        {
            return authorization;
        }
        var picked = await PickAsync(token.AccessToken, pick, cancellationToken);
        return picked.Status == DriveAuthorizationStatus.Authorized ? picked with { Token = token } : picked;
    }

    public async Task<DriveAuthorization> PickAsync(string accessToken, DrivePick pick, CancellationToken cancellationToken)
    {
        IReadOnlyList<string>? picked;
        try
        {
            picked = await showPicker(accessToken, pick, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Boundary: Google Picker is a script Google serves, and how it fails to load is not listed.
            return DriveAuthorization.Failed(ex.Message);
        }
        // Picking nothing ends as cancelled, as closing the picker in the authorization of the other apps does.
        return picked is { Count: > 0 }
            ? new DriveAuthorization(DriveAuthorizationStatus.Authorized, null, picked, null)
            : DriveAuthorization.Cancelled;
    }

    /// <summary>
    /// Always fails as <see cref="DriveFailure.ReconnectNeeded"/>: the browser has no refresh token, and only the user's
    /// click may open the popup.
    /// </summary>
    public Task<TokenResponse> RefreshAsync(string refreshToken, CancellationToken cancellationToken) =>
        Task.FromException<TokenResponse>(new DriveException(DriveFailure.ReconnectNeeded, "Google gives the browser no refresh token."));

    // Neither access_type=offline nor prompt=consent: Google refuses the first with this flow, and the second would ask
    // the user to allow the app again each hour.
    private GoogleOAuth2Options Options() => new()
    {
        ClientId = DriveApp.WebClientId,
        RedirectUri = redirectUri,
        Scopes = [DriveApp.Scope],
    };
}
