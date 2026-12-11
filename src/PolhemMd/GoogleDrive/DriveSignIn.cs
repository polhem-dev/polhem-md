using System.ComponentModel;
using System.Net.Sockets;
using Polhem.OAuth2;

namespace PolhemMd.GoogleDrive;

/// <summary>
/// Asks Google for access to Drive from the desktop with <see cref="LoopbackOAuth2Client"/>: the system browser, a
/// loopback redirect and PKCE, with the <c>drive.file</c> scope alone. The picker for desktop apps runs in the same
/// authorization, so picking files also connects the app.
/// </summary>
/// <param name="http">The client for the token endpoint.</param>
/// <param name="clientSecret">The Desktop client's secret, which Google requires; see <see cref="DriveApp"/>.</param>
/// <param name="openBrowser">Opens the authorization page, or <see langword="null"/> for the system's default browser.</param>
internal sealed class DriveSignIn(HttpClient http, string clientSecret, Func<Uri, Task>? openBrowser = null) : IDriveSignIn
{
    /// <summary>How long the user has to finish in the browser before the authorization stops.</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromMinutes(5);

    public async Task<DriveAuthorization> AuthorizeAsync(DrivePick pick, CancellationToken cancellationToken)
    {
        var client = new LoopbackOAuth2Client(Options(pick), http) { Timeout = Timeout };
        if (openBrowser is not null)
        {
            client.OpenBrowser = openBrowser;
        }
        TokenAuthorizationResult result;
        try
        {
            result = await client.AuthorizeAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is SocketException or Win32Exception or PlatformNotSupportedException or InvalidOperationException or HttpRequestException)
        {
            // No loopback port to listen on, or no browser to open: nothing reached Google.
            return DriveAuthorization.Failed(ex.Message);
        }
        return DriveOAuth.ToAuthorization(result);
    }

    public Task<TokenResponse> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var client = new LoopbackOAuth2Client(Options(DrivePick.None), http);
        return DriveOAuth.RefreshAsync(() => client.RefreshTokenAsync(refreshToken, cancellationToken), cancellationToken);
    }

    private GoogleOAuth2Options Options(DrivePick pick) => DriveOAuth.Options(pick, DriveApp.ClientId, clientSecret, DriveApp.RedirectUri);
}
