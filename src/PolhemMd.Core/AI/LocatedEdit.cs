namespace PolhemMd.AI;

/// <summary>A proposed edit found in the document: the range it replaces and the text that replaces it.</summary>
internal sealed record LocatedEdit(int Start, int Length, string Original, string Replacement);
