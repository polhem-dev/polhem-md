namespace PolhemMd.AI;

/// <summary>Finds where in the document each proposed edit applies.</summary>
internal static class EditLocator
{
    private const int MaxQuoted = 60;

    /// <summary>
    /// Finds each edit's original text in the document. An edit whose text is missing, appears more than once, or
    /// overlaps an edit found before it is left out with a reason the model can act on.
    /// </summary>
    /// <param name="text">The document.</param>
    /// <param name="edits">The edits, as the model gave them.</param>
    /// <param name="preferred">
    /// The part of the document the request was about, such as the selection that was sent: an original that appears
    /// more than once but only once in this range is taken from it.
    /// </param>
    public static EditPlan Locate(string text, IReadOnlyList<ProposedEdit> edits, (int Start, int Length)? preferred = null)
    {
        var located = new List<LocatedEdit>();
        var problems = new List<string>();

        foreach (var edit in edits)
        {
            var original = edit.Original ?? string.Empty;
            var replacement = edit.Replacement ?? string.Empty;
            if (original.Length == 0)
            {
                problems.Add("An edit had no original text. Quote the passage to change, including the text around an insertion.");
                continue;
            }
            if (string.Equals(original, replacement, StringComparison.Ordinal))
            {
                continue;
            }

            var matches = FindAll(text, original);
            if (matches.Count == 0 && NormalizeLineEndings(original) is var normalized && normalized != original)
            {
                original = normalized;
                replacement = NormalizeLineEndings(replacement);
                matches = FindAll(text, original);
            }

            if (matches.Count == 0)
            {
                problems.Add($"\"{Quote(original)}\" was not found in the document. Copy the original text exactly.");
                continue;
            }
            if (matches.Count > 1 && preferred is { } range)
            {
                var inside = matches.Where(m => m >= range.Start && m + original.Length <= range.Start + range.Length).ToList();
                if (inside.Count == 1)
                {
                    matches = inside;
                }
            }
            if (matches.Count > 1)
            {
                problems.Add($"\"{Quote(original)}\" appears {matches.Count} times. Include more of the surrounding text so it appears once.");
                continue;
            }

            var start = matches[0];
            if (located.Any(e => start < e.Start + e.Length && e.Start < start + original.Length))
            {
                problems.Add($"\"{Quote(original)}\" overlaps another edit. Combine overlapping changes into one edit.");
                continue;
            }
            located.Add(new LocatedEdit(start, original.Length, original, replacement));
        }

        located.Sort((a, b) => a.Start.CompareTo(b.Start));
        return new EditPlan(located, problems);
    }

    private static List<int> FindAll(string text, string value)
    {
        var matches = new List<int>();
        for (var index = text.IndexOf(value, StringComparison.Ordinal); index >= 0; index = text.IndexOf(value, index + 1, StringComparison.Ordinal))
        {
            matches.Add(index);
        }
        return matches;
    }

    private static string NormalizeLineEndings(string value) => value.Replace("\r\n", "\n", StringComparison.Ordinal);

    private static string Quote(string value)
    {
        var line = value.ReplaceLineEndings(" ");
        return line.Length <= MaxQuoted ? line : line[..MaxQuoted] + "…";
    }
}
