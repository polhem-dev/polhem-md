namespace PolhemMd.AI;

/// <summary>A document sent with a request for the model to read, which it cannot propose edits to.</summary>
/// <param name="Path">The document's file.</param>
/// <param name="Text">The document's text, shortened to <see cref="MaxLength"/> characters.</param>
/// <param name="IsShortened">Whether the text was cut at <see cref="MaxLength"/>.</param>
internal sealed record ReferenceDocument(string Path, string Text, bool IsShortened)
{
    /// <summary>The longest text sent for one document, so a few long files do not fill the model's context.</summary>
    public const int MaxLength = 60_000;

    public string Name => System.IO.Path.GetFileName(Path);

    public static ReferenceDocument Create(string path, string text) =>
        text.Length > MaxLength ? new(path, text[..MaxLength], true) : new(path, text, false);

    /// <summary>The text as the model reads it, noting where it was cut.</summary>
    public string ContextText => IsShortened ? Text + "\n\n[The rest of this document was left out.]" : Text;
}
