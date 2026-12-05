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
    /// The part of <see cref="LineText"/> to show for the match: at most <paramref name="before"/> characters ahead of it
    /// and <paramref name="after"/> after it, with an ellipsis where the line goes on, and leading white space dropped.
    /// Returns the text and where the match starts in it.
    /// </summary>
    public (string Text, int MatchStart) Excerpt(int before = 12, int after = 120)
    {
        var start = Column;
        while (start > 0 && Column - start < before)
        {
            start--;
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
}
