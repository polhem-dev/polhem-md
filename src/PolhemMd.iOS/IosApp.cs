using System.Runtime.Versioning;
using Foundation;
using PolhemMd.Credentials;
using PolhemMd.Folders;
using PolhemMd.Settings;

namespace PolhemMd;

/// <summary>
/// The app on iPhone and iPad, which keeps credentials in the iOS Keychain, reaches the files picked in the Files app
/// through their bookmarks, and signs in to Google Drive in the system's browser session.
/// </summary>
[SupportedOSPlatform("ios")]
internal sealed class IosApp : SingleViewApp
{
    protected override ICredentialStore CreateCredentialStore() => new KeychainCredentialStore(ICredentialStore.ServiceName);

    protected override IFolderBookmarks CreateBookmarks() => new IosFolderBookmarks();

    /// <summary>
    /// Keeps the settings, and the app's data beside them, in Application Support. .NET's application data folder on
    /// iOS lies under Documents, which the Files app shows once an app shares its documents.
    /// </summary>
    protected override SettingsStore CreateSettingsStore()
    {
        var support = NSFileManager.DefaultManager.GetUrls(NSSearchPathDirectory.ApplicationSupportDirectory, NSSearchPathDomain.User)[0].Path!;
        return new SettingsStore(Path.Combine(support, "Polhem MD", "settings.json"));
    }

    protected override GoogleDrive.IDriveSignIn? CreateDriveSignIn(HttpClient http) =>
        new GoogleDrive.AppDriveSignIn(http, GoogleDrive.DriveApp.IosClientId, WebAuthentication.AuthenticateAsync);
}
