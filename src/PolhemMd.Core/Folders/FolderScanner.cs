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
            if (budget <= 0 || !IsListedFolder(name))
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

        AddFiles(entries, files, ref budget);
        return entries;
    }

    /// <summary>Adds the Markdown files that are not hidden, while the budget lasts.</summary>
    private static void AddFiles(List<FolderEntry> entries, string[] files, ref int budget)
    {
        foreach (var file in files)
        {
            if (budget <= 0)
            {
                return;
            }
            var name = Path.GetFileName(file);
            if (IsListedFile(name))
            {
                entries.Add(new FolderEntry(name, file, false, []));
                budget--;
            }
        }
    }

    /// <summary>Whether a folder of that name is listed: one that is not hidden and holds no dependencies.</summary>
    internal static bool IsListedFolder(string name) => !IsHidden(name) && !s_skippedFolders.Contains(name);

    /// <summary>Whether a file of that name is listed: a Markdown file that is not hidden.</summary>
    internal static bool IsListedFile(string name) => !IsHidden(name) && DocumentFile.IsMarkdownFile(name);

    private static bool IsHidden(string name) => name.StartsWith('.');
}
