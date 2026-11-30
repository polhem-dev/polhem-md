namespace PolhemMd.Documents;

/// <summary>A document could not be read from the web; the message says why, in the interface language.</summary>
public sealed class RemoteDocumentException(string message, Exception? inner = null) : Exception(message, inner);
