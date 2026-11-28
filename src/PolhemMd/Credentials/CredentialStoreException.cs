namespace PolhemMd.Credentials;

/// <summary>The system's credential store refused or failed an operation.</summary>
internal sealed class CredentialStoreException(string message) : Exception(message);
