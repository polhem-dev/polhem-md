using Polhem.Markdown.Avalonia;

namespace PolhemMd.Views;

/// <summary>
/// The Edit menu's commands that expand and shrink the selection along the structure of the text. They go to the editor
/// that has the focus, as the clipboard commands do, and do nothing elsewhere.
/// </summary>
internal sealed partial class DocumentWorkbench
{
    public void ExpandSelection()
    {
        if (FocusTarget() is MarkdownEditor editor)
        {
            editor.ExpandSelection();
        }
    }

    public void ShrinkSelection()
    {
        if (FocusTarget() is MarkdownEditor editor)
        {
            editor.ShrinkSelection();
        }
    }
}
