using System.Runtime.Versioning;
using PolhemMd.Credentials;

namespace PolhemMd;

/// <summary>
/// The app on Android phones and tablets. It keeps the settings, and the app's data beside them, in the app's private
/// storage, where .NET's application data folder lies on Android, and the credentials there too, encrypted with a key
/// held in the Android Keystore. Files and Google Drive take the defaults of <see cref="SingleViewApp"/> until the
/// Android ways to reach them are added.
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
}
