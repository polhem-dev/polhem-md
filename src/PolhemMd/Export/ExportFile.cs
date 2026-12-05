using PolhemMd.Documents;

namespace PolhemMd.Export;

/// <summary>What the exports share about the files they write.</summary>
internal static class ExportFile
{
    /// <summary>
    /// The name the save dialog suggests: the document's front matter title, or else its name with the export's
    /// extension in place of Markdown's.
    /// </summary>
    /// <param name="title">The document's front matter title, or <see langword="null"/> when it has none.</param>
    /// <param name="displayName">The document's name: its file name, the name in its address, or "Untitled".</param>
    /// <param name="extension">The export's extension, without the dot.</param>
    public static string SuggestedName(string? title, string displayName, string extension)
    {
        if (title is not null && FileNameOf(title) is { Length: > 0 } fromTitle)
        {
            return $"{fromTitle}.{extension}";
        }
        var name = DocumentFile.IsMarkdownFile(displayName) ? Path.GetFileNameWithoutExtension(displayName) : displayName;
        return $"{name}.{extension}";
    }

    /// <summary>
    /// The title with the characters a file name may not hold on any of the systems the app runs on taken out, and
    /// without the dots and spaces Windows drops from a name's end.
    /// </summary>
    private static string FileNameOf(string title)
    {
        var name = new string([.. title.Select(c => char.IsControl(c) || s_notInNames.Contains(c) ? ' ' : c)]);
        return string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries)).TrimEnd('.', ' ');
    }

    private static readonly HashSet<char> s_notInNames = ['/', '\\', ':', '*', '?', '"', '<', '>', '|'];
}
