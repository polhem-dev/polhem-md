using System.Runtime.Versioning;
using PolhemMd.Credentials;

namespace PolhemMd;

/// <summary>The app on iPhone and iPad, which keeps credentials in the iOS Keychain.</summary>
[SupportedOSPlatform("ios")]
internal sealed class IosApp : SingleViewApp
{
    protected override ICredentialStore CreateCredentialStore() => new KeychainCredentialStore(ICredentialStore.ServiceName);
}
