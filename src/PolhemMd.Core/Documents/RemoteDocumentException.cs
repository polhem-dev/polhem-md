using System.Net;

namespace PolhemMd.Documents;

/// <summary>A document could not be read from the web; the message says why, in the interface language.</summary>
public sealed class RemoteDocumentException(string message, Exception? inner = null, HttpStatusCode? statusCode = null) : Exception(message, inner)
{
    /// <summary>The status the server answered with, when it answered with an error.</summary>
    public HttpStatusCode? StatusCode { get; } = statusCode;
}
