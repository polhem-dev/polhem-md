namespace PolhemMd.Credentials;

/// <summary>Picks the credential store of the operating system the app runs on.</summary>
internal static class CredentialStores
{
    /// <summary>The service name the secrets are filed under in every store.</summary>
    public const string ServiceName = "Polhem MD";

    /// <summary>
    /// The system's store, or one in memory when the system has none, such as Linux without a keyring service.
    /// </summary>
    /// <remarks>On Linux this asks the keyring service over D-Bus, which can take a while; call it off the UI thread.</remarks>
    public static ICredentialStore CreateForCurrentPlatform()
    {
        if (OperatingSystem.IsMacOS())
        {
            return new MacKeychainCredentialStore(ServiceName);
        }
        if (OperatingSystem.IsWindows())
        {
            return new WindowsCredentialStore(ServiceName);
        }
        if (OperatingSystem.IsLinux() && LinuxSecretServiceCredentialStore.TryCreate(ServiceName) is { } secretService)
        {
            return secretService;
        }
        return new InMemoryCredentialStore();
    }
}
