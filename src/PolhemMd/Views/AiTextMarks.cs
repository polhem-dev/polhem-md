using Avalonia.Media;
using Polhem.Markdown.Avalonia;
using PolhemMd.AI;

namespace PolhemMd.Views;

/// <summary>
/// Draws the text the AI wrote, from accepted edits, in a violet text color until the user changes it: an edit by the
/// user takes the edited part out of the AI text.
/// </summary>
internal sealed class AiTextMarks
{
    // A lighter violet on the dark theme and a deeper one on the light theme, so the text keeps its contrast.
    private static readonly SolidColorBrush s_darkText = new(Color.FromRgb(0xB9, 0xA7, 0xF8));
    private static readonly SolidColorBrush s_lightText = new(Color.FromRgb(0x6D, 0x4A, 0xD8));

    private readonly MarkdownEditor _editor;
    private readonly Func<bool> _isShown;

    public AiTextMarks(MarkdownEditor editor, Func<bool> isShown)
    {
        _editor = editor;
        _isShown = isShown;
        editor.ActualThemeVariantChanged += (_, _) => Show();
    }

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
        OnTextChanged(_editor.Markdown ?? string.Empty);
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

    /// <summary>Draws the AI text's color, or removes it when the setting is off.</summary>
    public void Show()
    {
        _editor.ClearMarks(this);
        if (!_isShown())
        {
            return;
        }
        var brush = _editor.ActualThemeVariant == Avalonia.Styling.ThemeVariant.Dark ? s_darkText : s_lightText;
        foreach (var (start, length) in _ranges.Ranges)
        {
            _editor.AddMark(start, length, MarkdownRangeMarkStyle.Foreground, brush, this);
        }
    }
}
