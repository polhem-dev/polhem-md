using System.ComponentModel;

namespace PolhemMd.AI;

/// <summary>One change the model proposes: a passage copied from the document, and the text to put in its place.</summary>
/// <remarks>
/// Both members are <c>required</c> so the tool's JSON Schema lists them as required. Apple's on-device model decodes
/// under the schema, and with both optional it kept generating the edits array without ending, until the system's
/// model service refused every request for memory pressure.
/// </remarks>
internal sealed class ProposedEdit
{
    [Description("The exact text to replace, copied character for character from the document, long enough to appear only once.")]
    public required string Original { get; set; }

    [Description("The text that replaces it. To insert, repeat the surrounding text from Original with the new text added; to delete, leave it empty.")]
    public required string Replacement { get; set; }
}
