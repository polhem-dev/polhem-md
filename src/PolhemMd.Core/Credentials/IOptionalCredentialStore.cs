namespace PolhemMd.Credentials;

/// <summary>
/// A store the user chooses whether to keep secrets in beyond this run, as in a browser, where the only place to keep
/// them is the site's storage.
/// </summary>
internal interface IOptionalCredentialStore : ICredentialStore
{
    /// <summary>
    /// Whether the secrets are kept for later runs. Turned off, the kept ones are removed and the secrets stay in memory
    /// for this run only; turned on, the secrets in memory are kept.
    /// </summary>
    /// <exception cref="CredentialStoreException">The store could not be written.</exception>
    bool KeepsSecrets { get; set; }
}
