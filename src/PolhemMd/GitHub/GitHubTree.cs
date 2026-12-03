using PolhemMd.Folders;

namespace PolhemMd.GitHub;

/// <summary>
/// Builds the sidebar's tree from the paths of a repository's Markdown files, as <see cref="FolderScanner"/> does for a
/// folder: folders first and each group by name, with hidden entries and dependency folders left out.
/// </summary>
internal static class GitHubTree
{
    private static readonly HashSet<string> s_skippedFolders = new(["node_modules"], StringComparer.OrdinalIgnoreCase);

    /// <summary>The tree of the files at <paramref name="paths"/>; an entry's full path is its path in the repository.</summary>
    public static IReadOnlyList<FolderEntry> Build(IEnumerable<string> paths)
    {
        var root = new Node(string.Empty, string.Empty);
        var budget = FolderScanner.MaxEntries;
        foreach (var path in paths.Order(StringComparer.Ordinal))
        {
            var segments = path.Split('/');
            if (budget <= 0)
            {
                break;
            }
            if (segments.Length - 1 > FolderScanner.MaxDepth + 1 || segments.Any(IsSkipped))
            {
                continue;
            }
            var node = root;
            for (var i = 0; i < segments.Length - 1; i++)
            {
                if (!node.Folders.TryGetValue(segments[i], out var child))
                {
                    child = new Node(segments[i], string.Join('/', segments.Take(i + 1)));
                    node.Folders[segments[i]] = child;
                    budget--;
                }
                node = child;
            }
            node.Files.Add(new FolderEntry(segments[^1], path, false, []));
            budget--;
        }
        return root.Entries();
    }

    private static bool IsSkipped(string segment) => segment.StartsWith('.') || s_skippedFolders.Contains(segment);

    private sealed class Node(string name, string path)
    {
        public Dictionary<string, Node> Folders { get; } = new(StringComparer.Ordinal);

        public List<FolderEntry> Files { get; } = [];

        public FolderEntry ToEntry() => new(name, path, true, Entries());

        public List<FolderEntry> Entries() =>
        [
            .. Folders.Values.Select(f => f.ToEntry()).OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase),
            .. Files.OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase),
        ];
    }
}
