using PolhemMd.Documents;

namespace PolhemMd.Folders;

/// <summary>Creates an empty Markdown file in a folder from the name the user typed.</summary>
internal static class NewFile
{
    /// <summary>
    /// The file a typed name stands for: in the folder itself, with ".md" added unless it already ends in a Markdown
    /// extension. Returns what is wrong with the name instead when it cannot be used.
    /// </summary>
    public static (string? Path, string? Error) Resolve(string folder, string typed)
    {
        var name = typed.Trim();
        if (name.Length == 0)
        {
            return (null, "Enter a name for the file.");
        }
        if (name is "." or ".." || name.IndexOfAny([.. Path.GetInvalidFileNameChars(), '/', '\\']) >= 0)
        {
            return (null, "A file name cannot contain / or \\ or other special characters.");
        }
        if (!DocumentFile.IsMarkdownFile(name))
        {
            name += ".md";
        }
        var path = Path.Combine(Path.GetFullPath(folder), name);
        return File.Exists(path) || Directory.Exists(path) ? (null, $"{name} already exists.") : (path, null);
    }

    /// <summary>Creates the empty file, failing rather than replacing one that appeared in the meantime.</summary>
    /// <exception cref="IOException">The file exists or could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder cannot be written to.</exception>
    public static void Create(string path)
    {
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
    }
}
