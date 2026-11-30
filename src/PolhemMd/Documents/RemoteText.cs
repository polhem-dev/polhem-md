namespace PolhemMd.Documents;

/// <summary>Text read from the web, with the media type the server gave it, if any.</summary>
internal sealed record RemoteText(string Text, string? MediaType);
