namespace PolhemMd.Documents;

/// <summary>
/// The text of a document that has no place to be written to or kept in, as <see cref="UnsavedTextStore"/> keeps it so a
/// web page that is reloaded or closed gets it back (polhem-dev/polhem-md#304).
/// </summary>
internal sealed class UnsavedText
{
    /// <summary>What tells the document's kept text apart from the others'.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>The name of the file the document was read from; <see langword="null"/> for a new document.</summary>
    public string? Name { get; set; }

    /// <summary>The file's text as it was read or last saved; empty for a new document.</summary>
    public string Saved { get; set; } = string.Empty;

    /// <summary>The user's text.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>When the text was kept, which orders the documents as they come back.</summary>
    public DateTimeOffset Kept { get; set; }
}
