namespace PolhemMd.Credentials;

/// <summary>Keeps secrets such as API keys out of the settings file.</summary>
internal interface ICredentialStore
{
    /// <summary>The service name the secrets are filed under in every store.</summary>
    const string ServiceName = "Polhem MD";

    /// <summary>Where the secrets go, in words for the settings page, such as "the macOS Keychain".</summary>
    string Description { get; }

    /// <summary>Whether a secret outlives the app; <see langword="false"/> when it is only held in memory.</summary>
    bool IsPersistent { get; }

    /// <summary>The secret stored for the account, or <see langword="null"/> when there is none.</summary>
    /// <exception cref="CredentialStoreException">The store could not be read.</exception>
    string? Get(string account);

    /// <exception cref="CredentialStoreException">The store could not be written.</exception>
    void Set(string account, string secret);

    /// <summary>Removes the account's secret; removing one that does not exist does nothing.</summary>
    /// <exception cref="CredentialStoreException">The store could not be written.</exception>
    void Remove(string account);
}
