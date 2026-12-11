using Polhem.OAuth2;

namespace PolhemMd.GoogleDrive;

/// <summary>
/// Asks Google for the app's access in the system browser, and refreshes it. Desktop apps do it with a loopback redirect
/// (<c>DriveSignIn</c> in the desktop app); a mobile app would do it its own way.
/// </summary>
internal interface IDriveSignIn
{
    /// <summary>
    /// Opens Google's consent page in the browser, with the picker after it offering what <paramref name="pick"/> says,
    /// and waits until the user comes back, cancels or runs out of time. Never tries again by itself.
    /// </summary>
    Task<DriveAuthorization> AuthorizeAsync(DrivePick pick, CancellationToken cancellationToken);

    /// <summary>A new access token for the refresh token. Opens no browser.</summary>
    /// <exception cref="DriveException">
    /// Google no longer takes the refresh token (<see cref="DriveFailure.ReconnectNeeded"/>), or could not be reached.
    /// </exception>
    Task<TokenResponse> RefreshAsync(string refreshToken, CancellationToken cancellationToken);
}
