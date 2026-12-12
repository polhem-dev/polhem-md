using System.Runtime.Versioning;

namespace PolhemMd;

/// <summary>
/// The app on Android phones and tablets. It keeps the settings, and the app's data beside them, in the app's private
/// storage, where .NET's application data folder lies on Android; credentials, files and Google Drive take the defaults
/// of <see cref="SingleViewApp"/> until the Android ways to keep and reach them are added.
/// </summary>
[SupportedOSPlatform("android")]
internal sealed class AndroidApp : SingleViewApp
{
}
