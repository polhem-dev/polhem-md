namespace PolhemMd.Folders;

/// <summary>A place in a file where a folder search found its text.</summary>
/// <param name="Offset">Where the match starts in the file's text.</param>
/// <param name="Length">How long the match is.</param>
/// <param name="Line">The match's line, counted from 1.</param>
/// <param name="Column">Where the match starts in <paramref name="LineText"/>.</param>
/// <param name="LineText">The whole line the match is on, without its line break.</param>
internal sealed record FolderSearchMatch(int Offset, int Length, int Line, int Column, string LineText)
{
    /// <summary>
    /// The part of <see cref="LineText"/> to show for the match: at most <paramref name="before"/> columns ahead of it and
    /// <paramref name="after"/> characters after it, with an ellipsis where the line goes on, and leading white space
    /// dropped. Returns the text and where the match starts in it.
    /// </summary>
    /// <remarks>
    /// The text ahead is measured in columns, a CJK character taking two, because a result row is narrow: counted in
    /// characters, the text ahead of a match in a CJK line fills the row and pushes the match past its end.
    /// </remarks>
    public (string Text, int MatchStart) Excerpt(int before = 10, int after = 120)
    {
        var start = Column;
        var columns = 0;
        while (start > 0 && columns + Columns(LineText[start - 1]) <= before)
        {
            start--;
            columns += Columns(LineText[start]);
        }
        while (start < Column && char.IsWhiteSpace(LineText[start]))
        {
            start++;
        }
        // A surrogate pair is never cut in two.
        if (start > 0 && start < LineText.Length && char.IsLowSurrogate(LineText[start]))
        {
            start--;
        }
        var end = Math.Min(LineText.Length, Column + Length + after);
        if (end < LineText.Length && end > 0 && char.IsHighSurrogate(LineText[end - 1]))
        {
            end--;
        }
        var lead = start > 0 && !LineText[..start].All(char.IsWhiteSpace) ? "…" : string.Empty;
        var tail = end < LineText.Length ? "…" : string.Empty;
        return (lead + LineText[start..end] + tail, lead.Length + Column - start);
    }

    /// <summary>How many columns a character takes: two for the wide characters of East Asian scripts, else one.</summary>
    private static int Columns(char c) => c switch
    {
        >= '\u1100' and <= '\u115F' => 2,
        >= '\u2E80' and <= '\uA4CF' => 2,
        >= '\uAC00' and <= '\uD7A3' => 2,
        >= '\uF900' and <= '\uFAFF' => 2,
        >= '\uFE30' and <= '\uFE4F' => 2,
        >= '\uFF00' and <= '\uFF60' => 2,
        >= '\uFFE0' and <= '\uFFE6' => 2,
        _ => 1,
    };
}
