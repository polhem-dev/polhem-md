using System.ComponentModel;

namespace PolhemMd.AI;

/// <summary>One change the model proposes: a passage copied from the document, and the text to put in its place.</summary>
internal sealed class ProposedEdit
{
    [Description("The exact text to replace, copied character for character from the document, long enough to appear only once.")]
    public string Original { get; set; } = string.Empty;

    [Description("The text that replaces it. To insert, repeat the surrounding text from Original with the new text added; to delete, leave it empty.")]
    public string Replacement { get; set; } = string.Empty;
}
