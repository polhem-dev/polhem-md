namespace PolhemMd.Credentials;

/// <summary>Picks the credential store of the operating system the app runs on.</summary>
internal static class CredentialStores
{
    /// <summary>
    /// The system's store, or one in memory when the system has none, such as Linux without a keyring service.
    /// </summary>
    /// <remarks>On Linux this asks the keyring service over D-Bus, which can take a while; call it off the UI thread.</remarks>
    public static ICredentialStore CreateForCurrentPlatform()
    {
        if (OperatingSystem.IsMacOS())
        {
            return new KeychainCredentialStore(ICredentialStore.ServiceName);
        }
        if (OperatingSystem.IsWindows())
        {
            return new WindowsCredentialStore(ICredentialStore.ServiceName);
        }
        if (OperatingSystem.IsLinux() && LinuxSecretServiceCredentialStore.TryCreate(ICredentialStore.ServiceName) is { } secretService)
        {
            return secretService;
        }
        return new InMemoryCredentialStore();
    }
}
