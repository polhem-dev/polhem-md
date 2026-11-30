namespace PolhemMd.Credentials;

/// <summary>The system's credential store refused or failed an operation.</summary>
public sealed class CredentialStoreException(string message) : Exception(message);
