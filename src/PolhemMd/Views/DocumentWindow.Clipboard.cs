using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.VisualTree;
using Polhem.Markdown.Avalonia;

namespace PolhemMd.Views;

/// <summary>
/// The Edit menu's clipboard commands. On macOS the menu takes their keys before any control sees them, so each one
/// goes to the control that has the focus: a text box, the editor, or a preview or chat reply whose text can be
/// selected. Without such a control they do nothing.
/// </summary>
internal sealed partial class DocumentWindow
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

    public void Copy()
    {
        switch (FocusTarget())
        {
            case TextBox box:
                box.Copy();
                break;
            case MarkdownEditor editor:
                editor.Copy();
                break;
            case MarkdownViewer:
                SendKeyToFocus(keys => keys.Copy);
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
            case MarkdownViewer:
                SendKeyToFocus(keys => keys.SelectAll);
                break;
            case SelectableTextBlock block:
                block.SelectAll();
                break;
        }
    }

    /// <summary>
    /// The control the clipboard commands go to: the focused text box, or else the editor or viewer that holds the
    /// focus, or else a selectable text that has it. The editor's own text area is a text box of AvaloniaEdit's, not Avalonia's, so it is found
    /// through its ancestors.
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

    /// <summary>
    /// Gives the focused control the platform's key for a command, as if the menu had not taken it.
    /// HACK: The viewer selects and copies only through its own keys; it has no public method for either. Remove this
    /// once it has them (https://github.com/polhem-dev/polhem-markdown/issues/133).
    /// </summary>
    private void SendKeyToFocus(Func<PlatformHotkeyConfiguration, List<KeyGesture>> command)
    {
        if (FocusManager?.GetFocusedElement() is Control focused
            && Application.Current?.PlatformSettings?.HotkeyConfiguration is { } keys
            && command(keys).FirstOrDefault() is { } gesture)
        {
            focused.RaiseEvent(new KeyEventArgs { RoutedEvent = KeyDownEvent, Key = gesture.Key, KeyModifiers = gesture.KeyModifiers, Source = focused });
        }
    }
}
