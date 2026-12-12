using System.Runtime.Versioning;
using Android.App;
using Android.Gms.Auth.Api.Identity;
using Android.Gms.Common.Apis;
using Android.Gms.Extensions;
using TokenResponse = Polhem.OAuth2.TokenResponse;

namespace PolhemMd.GoogleDrive;

/// <summary>
/// Asks Google for access to Drive with Google Identity Services' <c>AuthorizationClient</c>, which gives the access token
/// on the device. Google offers Android clients no OAuth redirect an app can catch, so this does not go through
/// Polhem.OAuth2 (polhem-dev/polhem-md#251). The OAuth client is the Android one Google matches by the package name and
/// signing certificate; the app names no client ID.
/// </summary>
/// <remarks>
/// Google gives the app no refresh token. <see cref="DriveSession"/> keeps <see cref="RefreshToken"/> in its place, and a
/// refresh asks <c>AuthorizationClient</c> again, which returns a new token without showing anything while the user's
/// grant stands. The picker of the desktop and iOS apps is not part of this flow, so an authorization that asks to pick
/// shows <see cref="AndroidDrivePicker"/> after it (polhem-dev/polhem-md#263).
/// </remarks>
[SupportedOSPlatform("android26.0")]
internal sealed class AndroidDriveSignIn : IDriveSignIn
{
    /// <summary>What stands for a refresh token, which tells a refresh to ask <c>AuthorizationClient</c> again.</summary>
    public const string RefreshToken = "android-authorization-client";

    // Google does not say how long the token lasts; its access tokens last an hour. A shorter life makes the session ask
    // for a new one before Drive refuses it, and a refused one is asked for again anyway.
    private static readonly TimeSpan s_lifetime = TimeSpan.FromMinutes(55);

    public async Task<DriveAuthorization> AuthorizeAsync(DrivePick pick, CancellationToken cancellationToken)
    {
        try
        {
            if (await RequestAsync(interactive: true, cancellationToken) is not { } token)
            {
                return DriveAuthorization.Cancelled;
            }
            return pick == DrivePick.None
                ? new DriveAuthorization(DriveAuthorizationStatus.Authorized, token, [], null)
                : await AndroidDrivePicker.PickAsync(token.AccessToken, token, pick, cancellationToken);
        }
        catch (ApiException ex)
        {
            return DriveAuthorization.Failed(ex.Message ?? ex.GetType().Name);
        }
    }

    public async Task<TokenResponse> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        try
        {
            return await RequestAsync(interactive: false, cancellationToken)
                ?? throw new DriveException(DriveFailure.ReconnectNeeded, "Google asks the user to allow the app again.");
        }
        catch (ApiException ex)
        {
            throw new DriveException(DriveFailure.Other, ex.Message ?? ex.GetType().Name, ex);
        }
    }

    /// <summary>
    /// A token for the Drive scope, or <see langword="null"/> when the user cancelled Google's screen, or when Google needs
    /// to show it and <paramref name="interactive"/> is <see langword="false"/>.
    /// </summary>
    private static async Task<TokenResponse?> RequestAsync(bool interactive, CancellationToken cancellationToken)
    {
        var context = Android.App.Application.Context;
        var request = AuthorizationRequest.InvokeBuilder()
            .SetRequestedScopes([new Scope(DriveApp.Scope)])
            .Build();
        var result = await Identity.GetAuthorizationClient(context).Authorize(request).AsAsync<AuthorizationResult>();
        if (result.HasResolution)
        {
            if (!interactive || MainActivity.Current is not { } activity || result.PendingIntent is not { } pending)
            {
                return null;
            }
            var (code, data) = await activity.StartForResultAsync(pending.IntentSender, cancellationToken);
            if (code != Result.Ok || data is null)
            {
                return null;
            }
            result = Identity.GetAuthorizationClient(context).GetAuthorizationResultFromIntent(data);
        }
        return result.AccessToken is { Length: > 0 } accessToken
            ? new TokenResponse(accessToken, "Bearer", s_lifetime, RefreshToken, null, DriveApp.Scope, string.Empty)
            : null;
    }
}
