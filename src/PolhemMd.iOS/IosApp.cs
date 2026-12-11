using System.Runtime.Versioning;
using PolhemMd.Credentials;

namespace PolhemMd;

/// <summary>
/// The app on iPhone and iPad, which keeps credentials in the iOS Keychain and signs in to Google Drive in the system's
/// browser session.
/// </summary>
[SupportedOSPlatform("ios")]
internal sealed class IosApp : SingleViewApp
{
    protected override ICredentialStore CreateCredentialStore() => new KeychainCredentialStore(ICredentialStore.ServiceName);

    protected override GoogleDrive.IDriveSignIn? CreateDriveSignIn(HttpClient http) =>
        new GoogleDrive.AppDriveSignIn(http, GoogleDrive.DriveApp.IosClientId, WebAuthentication.AuthenticateAsync);
}
