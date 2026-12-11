namespace PolhemMd.Documents;

/// <summary>An image pasted or dropped into a document, with the name it is kept under in the document's images folder.</summary>
/// <param name="Name">The file name, without a folder.</param>
/// <param name="Data">The image's bytes, as they were copied.</param>
internal sealed record PastedImage(string Name, byte[] Data);
