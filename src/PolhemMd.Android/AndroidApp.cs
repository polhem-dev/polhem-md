using System.Runtime.Versioning;
using PolhemMd.Credentials;

namespace PolhemMd;

/// <summary>
/// The app on Android phones and tablets. It keeps the settings, and the app's data beside them, in the app's private
/// storage, where .NET's application data folder lies on Android, and the credentials there too, encrypted with a key
/// held in the Android Keystore. Google Drive is reached with a token Google Identity Services gives on the device.
/// </summary>
[SupportedOSPlatform("android26.0")]
internal sealed class AndroidApp : SingleViewApp
{
    /// <summary>
    /// The credential file is kept in the folder Android leaves out of backups, so a restored copy never arrives on a
    /// device whose Keystore lacks the key to open it.
    /// </summary>
    protected override ICredentialStore CreateCredentialStore() =>
        new AndroidKeystoreCredentialStore(Path.Combine(Android.App.Application.Context.NoBackupFilesDir!.AbsolutePath, "credentials.json"));

    protected override GoogleDrive.IDriveSignIn? CreateDriveSignIn(HttpClient http) => new GoogleDrive.AndroidDriveSignIn();
}
