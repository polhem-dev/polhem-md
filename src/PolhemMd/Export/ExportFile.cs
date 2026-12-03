using PolhemMd.Documents;

namespace PolhemMd.Export;

/// <summary>What the exports share about the files they write.</summary>
internal static class ExportFile
{
    /// <summary>The name the save dialog suggests: the document's, with the export's extension in place of Markdown's.</summary>
    /// <param name="displayName">The document's name: its file name, the name in its address, or "Untitled".</param>
    /// <param name="extension">The export's extension, without the dot.</param>
    public static string SuggestedName(string displayName, string extension)
    {
        var name = DocumentFile.IsMarkdownFile(displayName) ? Path.GetFileNameWithoutExtension(displayName) : displayName;
        return $"{name}.{extension}";
    }
}
