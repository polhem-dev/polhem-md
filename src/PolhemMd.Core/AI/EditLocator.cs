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
            var (placed, problem) = LocateOne(text, edit, preferred, located);
            if (problem is not null)
            {
                problems.Add(problem);
            }
            else if (placed is not null)
            {
                located.Add(placed);
            }
        }

        located.Sort((a, b) => a.Start.CompareTo(b.Start));
        return new EditPlan(located, problems);
    }

    /// <summary>
    /// Places one edit in the text, beside the ones placed already. Returns the edit placed, nothing for an edit that
    /// changes nothing, or what is wrong with it.
    /// </summary>
    private static (LocatedEdit? Edit, string? Problem) LocateOne(
        string text, ProposedEdit edit, (int Start, int Length)? preferred, List<LocatedEdit> located)
    {
        var original = edit.Original ?? string.Empty;
        var replacement = edit.Replacement ?? string.Empty;
        if (original.Length == 0)
        {
            return (null, "An edit had no original text. Quote the passage to change, including the text around an insertion.");
        }
        if (string.Equals(original, replacement, StringComparison.Ordinal))
        {
            return (null, null);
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
            return (null, $"\"{Quote(original)}\" was not found in the document. Copy the original text exactly.");
        }
        matches = Narrow(matches, original.Length, preferred);
        if (matches.Count > 1)
        {
            return (null, $"\"{Quote(original)}\" appears {matches.Count} times. Include more of the surrounding text so it appears once.");
        }

        var start = matches[0];
        if (located.Exists(e => start < e.Start + e.Length && e.Start < start + original.Length))
        {
            return (null, $"\"{Quote(original)}\" overlaps another edit. Combine overlapping changes into one edit.");
        }
        return (new LocatedEdit(start, original.Length, original, replacement), null);
    }

    /// <summary>Of several matches, keeps the one inside the preferred range when only one is.</summary>
    private static List<int> Narrow(List<int> matches, int length, (int Start, int Length)? preferred)
    {
        if (matches.Count <= 1 || preferred is not { } range)
        {
            return matches;
        }
        var inside = matches.Where(m => m >= range.Start && m + length <= range.Start + range.Length).ToList();
        return inside.Count == 1 ? inside : matches;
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
