using Avalonia.Media;
using Polhem.Markdown.Avalonia;
using PolhemMd.AI;

namespace PolhemMd.Views;

/// <summary>
/// Tints the text the AI wrote, from accepted edits, until the user changes it: an edit by the user takes the edited
/// part out of the AI text.
/// </summary>
/// <remarks>
/// TODO: Show AI text in a lighter text color instead of a tint once the editor offers a mark that colors the text
/// (https://github.com/polhem-dev/polhem-markdown/issues/114).
/// </remarks>
internal sealed class AiTextMarks(MarkdownEditor editor, Func<bool> isShown)
{
    private static readonly SolidColorBrush s_tint = new(Color.FromArgb(0x1C, 0x8B, 0x5C, 0xF6));

    // Undo and redo bring back a text from before or after an accepted edit. Comparing their changes with the text
    // they replace would leave stray characters marked, so the ranges each such text had are remembered instead.
    private const int RememberedStates = 40;

    private readonly AiTextRanges _ranges = new();
    private readonly LinkedList<(string Text, (int Start, int Length)[] Ranges)> _states = new();
    private string _text = string.Empty;
    private string _previousText = string.Empty;
    private (int Start, int Length)[] _previousRanges = [];

    public IReadOnlyList<(int Start, int Length)> Ranges => _ranges.Ranges;

    /// <summary>Starts over with a document's text and the AI text kept for it.</summary>
    public void Reset(string text, IEnumerable<(int Start, int Length)> ranges)
    {
        _text = text;
        _states.Clear();
        _ranges.Clear();
        foreach (var (start, length) in ranges)
        {
            _ranges.Add(start, length);
        }
        Show();
    }

    /// <summary>Follows a change to the editor's text; the changed part is no longer AI text.</summary>
    public void OnTextChanged(string text)
    {
        if (AiTextRanges.Difference(_text, text) is not { } edit)
        {
            return;
        }
        _previousText = _text;
        _previousRanges = [.. _ranges.Ranges];
        if (_states.FirstOrDefault(s => s.Text.Length == text.Length && string.Equals(s.Text, text, StringComparison.Ordinal)) is { Text: not null } state)
        {
            _ranges.Set(state.Ranges);
        }
        else
        {
            _ranges.Edit(edit.Start, edit.Removed, edit.Inserted);
        }
        _text = text;
        Show();
    }

    /// <summary>Marks text the user just accepted from the AI, after the editor's text took it.</summary>
    public void Add(int start, int length)
    {
        OnTextChanged(editor.Markdown ?? string.Empty);
        _ranges.Add(start, length);
        Remember(_previousText, _previousRanges);
        Remember(_text, [.. _ranges.Ranges]);
        Show();
    }

    private void Remember(string text, (int Start, int Length)[] ranges)
    {
        for (var node = _states.First; node is not null; node = node.Next)
        {
            if (string.Equals(node.Value.Text, text, StringComparison.Ordinal))
            {
                _states.Remove(node);
                break;
            }
        }
        _states.AddFirst((text, ranges));
        if (_states.Count > RememberedStates)
        {
            _states.RemoveLast();
        }
    }

    /// <summary>Draws the tint, or removes it when the setting is off.</summary>
    public void Show()
    {
        editor.ClearMarks(this);
        if (!isShown())
        {
            return;
        }
        foreach (var (start, length) in _ranges.Ranges)
        {
            editor.AddMark(start, length, MarkdownRangeMarkStyle.Background, s_tint, this);
        }
    }
}
