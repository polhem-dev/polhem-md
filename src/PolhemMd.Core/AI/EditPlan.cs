namespace PolhemMd.AI;

/// <summary>The proposed edits that were found in the document, in document order, and why the others were not.</summary>
internal sealed record EditPlan(IReadOnlyList<LocatedEdit> Edits, IReadOnlyList<string> Problems);
