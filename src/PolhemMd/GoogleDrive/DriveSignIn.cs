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
        if (result.IsSuccess)
        {
            var picked = result.CallbackParameters.TryGetValue("picked_file_ids", out var ids) && ids is not null
                ? ids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                : [];
            return new DriveAuthorization(DriveAuthorizationStatus.Authorized, result.Token, picked, null);
        }
        return result.Exception switch
        {
            // The user cancelled on Google's page, or the picker found nothing to pick.
            OAuth2Exception { Error: "access_denied" } => DriveAuthorization.Cancelled,
            TimeoutException or OperationCanceledException => DriveAuthorization.Cancelled,
            { } other => DriveAuthorization.Failed(other.Message),
            _ => DriveAuthorization.Failed(string.Empty),
        };
    }

    public async Task<TokenResponse> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var client = new LoopbackOAuth2Client(Options(DrivePick.None), http);
        try
        {
            return await client.RefreshTokenAsync(refreshToken, cancellationToken);
        }
        catch (OAuth2Exception ex) when (ex.Error is "invalid_grant" or "unauthorized_client" or "invalid_client")
        {
            // The refresh token ran out, as it does after seven days while the consent screen is in testing, or the
            // access was removed in the Google Account.
            throw new DriveException(DriveFailure.ReconnectNeeded, ex.Message, ex);
        }
        catch (OAuth2Exception ex)
        {
            throw new DriveException(DriveFailure.Other, ex.Message, ex);
        }
        catch (HttpRequestException ex)
        {
            throw new DriveException(DriveFailure.Other, ex.Message, ex);
        }
        catch (System.Text.Json.JsonException ex)
        {
            throw new DriveException(DriveFailure.Other, ex.Message, ex);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new DriveException(DriveFailure.Other, "Google did not answer in time.", ex);
        }
    }

    /// <summary>
    /// The options of an authorization: the <c>drive.file</c> scope alone, which the picker requires, a refresh token
    /// with <c>access_type=offline</c>, and consent each time, which the picker requires and which makes Google give a
    /// refresh token again on a reconnect.
    /// </summary>
    internal GoogleOAuth2Options Options(DrivePick pick)
    {
        var options = new GoogleOAuth2Options
        {
            ClientId = DriveApp.ClientId,
            ClientSecret = clientSecret,
            RedirectUri = DriveApp.RedirectUri,
            Scopes = [DriveApp.Scope],
        };
        options.AuthorizationParameters["access_type"] = "offline";
        options.AuthorizationParameters["prompt"] = "consent";
        if (pick == DrivePick.None)
        {
            return options;
        }
        // NOTE: the picker has no parameter that opens it in a given folder. `file_ids` only filters what it lists, and
        // made picking fail in the test of polhem-dev/polhem-md#157.
        options.AuthorizationParameters["trigger_onepick"] = "true";
        if (pick != DrivePick.Folder)
        {
            options.AuthorizationParameters["allow_multiple"] = "true";
        }
        if (pick != DrivePick.Files)
        {
            options.AuthorizationParameters["allow_folder_selection"] = "true";
        }
        options.AuthorizationParameters["mimetypes"] = pick switch
        {
            DrivePick.Folder => DriveApp.FolderMimeType,
            DrivePick.FilesAndFolders => $"{DriveApp.MarkdownMimeType},{DriveApp.FolderMimeType}",
            _ => DriveApp.MarkdownMimeType,
        };
        return options;
    }
}
