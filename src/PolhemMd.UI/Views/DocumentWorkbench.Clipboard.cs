using Avalonia.Controls;
using Avalonia.VisualTree;
using Polhem.Markdown.Avalonia;

namespace PolhemMd.Views;

/// <summary>
/// The Edit menu's clipboard commands. On macOS the menu takes their keys before any control sees them, so each one
/// goes to the control that has the focus: a text box, the editor, or a preview or chat reply whose text can be
/// selected, through its own commands. Without such a control they do nothing.
/// </summary>
internal sealed partial class DocumentWorkbench
{
    public void Cut()
    {
        switch (FocusTarget())
        {
            case TextBox box:
                box.Cut();
                break;
            case MarkdownEditor editor:
                editor.Cut();
                break;
        }
    }

    public async Task CopyAsync()
    {
        switch (FocusTarget())
        {
            case TextBox box:
                box.Copy();
                break;
            case MarkdownEditor editor:
                editor.Copy();
                break;
            case MarkdownViewer viewer:
                await viewer.CopyAsync();
                break;
            case SelectableTextBlock block:
                block.Copy();
                break;
        }
    }

    public async Task PasteAsync()
    {
        switch (FocusTarget())
        {
            case TextBox box:
                box.Paste();
                break;
            case MarkdownEditor editor when editor == _active.Editor:
                // The document's own paste, which takes images as well as text.
                await _active.PasteAsync();
                break;
            case MarkdownEditor editor:
                await editor.PasteAsync();
                break;
        }
    }

    public void SelectAll()
    {
        switch (FocusTarget())
        {
            case TextBox box:
                box.SelectAll();
                break;
            case MarkdownEditor editor:
                editor.SelectAll();
                break;
            case MarkdownViewer viewer:
                viewer.SelectAll();
                break;
            case SelectableTextBlock block:
                block.SelectAll();
                break;
        }
    }

    /// <summary>
    /// The control the clipboard commands go to: the focused text box, or else the editor or viewer that holds the
    /// focus, or else a selectable text that has it. The editor's own text area is a text box of AvaloniaEdit's, not
    /// Avalonia's, so it is found through its ancestors.
    /// </summary>
    internal Control? FocusTarget()
    {
        if (FocusManager?.GetFocusedElement() is not Control focused)
        {
            return null;
        }
        if (focused is TextBox)
        {
            return focused;
        }
        // The viewer draws its text in selectable text blocks of its own, and its selection spans them, so the viewer
        // comes before the block that has the focus.
        var ancestors = focused.GetSelfAndVisualAncestors().OfType<Control>().ToList();
        return ancestors.FirstOrDefault(c => c is MarkdownEditor or MarkdownViewer)
            ?? ancestors.OfType<SelectableTextBlock>().FirstOrDefault();
    }
}
