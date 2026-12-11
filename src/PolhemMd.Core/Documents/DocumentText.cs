namespace PolhemMd.Documents;

/// <summary>A file's text, and whether the file starts with a UTF-8 byte order mark, which a save keeps.</summary>
internal sealed record DocumentText(string Text, bool HasByteOrderMark);
