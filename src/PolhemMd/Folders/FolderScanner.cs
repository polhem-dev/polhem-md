using PolhemMd.Documents;

namespace PolhemMd.Folders;

/// <summary>
/// Lists the Markdown files under a folder for the sidebar. Nothing is indexed or kept: the folder is read again when
/// it changes.
/// </summary>
internal static class FolderScanner
{
    /// <summary>The deepest level of folders listed under the root.</summary>
    public const int MaxDepth = 12;

    /// <summary>The most entries listed, so opening a very large folder stays quick.</summary>
    public const int MaxEntries = 5000;

    private static readonly HashSet<string> s_skippedFolders = new(["node_modules"], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Lists the folder's Markdown files and the folders that hold some, folders first and each group by name.
    /// Hidden entries (a name starting with a dot) and dependency folders are left out.
    /// </summary>
    public static IReadOnlyList<FolderEntry> Scan(string root)
    {
        var budget = MaxEntries;
        return ScanFolder(root, 0, ref budget);
    }

    private static List<FolderEntry> ScanFolder(string folder, int depth, ref int budget)
    {
        var entries = new List<FolderEntry>();
        if (depth > MaxDepth || budget <= 0)
        {
            return entries;
        }

        string[] directories;
        string[] files;
        try
        {
            directories = Directory.GetDirectories(folder);
            files = Directory.GetFiles(folder);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            return entries;
        }

        Array.Sort(directories, StringComparer.OrdinalIgnoreCase);
        Array.Sort(files, StringComparer.OrdinalIgnoreCase);

        foreach (var directory in directories)
        {
            var name = Path.GetFileName(directory);
            if (budget <= 0 || IsHidden(name) || s_skippedFolders.Contains(name))
            {
                continue;
            }
            var children = ScanFolder(directory, depth + 1, ref budget);
            if (children.Count > 0)
            {
                entries.Add(new FolderEntry(name, directory, true, children));
                budget--;
            }
        }

        foreach (var file in files)
        {
            var name = Path.GetFileName(file);
            if (budget <= 0)
            {
                break;
            }
            if (!IsHidden(name) && DocumentFile.IsMarkdownFile(file))
            {
                entries.Add(new FolderEntry(name, file, false, []));
                budget--;
            }
        }
        return entries;
    }

    private static bool IsHidden(string name) => name.StartsWith('.');
}
