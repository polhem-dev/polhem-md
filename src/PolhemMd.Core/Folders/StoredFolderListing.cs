using PolhemMd.Documents;

namespace PolhemMd.Folders;

/// <summary>What the sidebar lists of a folder handed over without a path, read again when asked.</summary>
/// <param name="Folder">The folder.</param>
/// <param name="Entries">
/// The Markdown files and the folders that hold some, as <see cref="FolderScanner"/> lists a folder on this computer.
/// Each entry's <see cref="FolderEntry.FullPath"/> is the item's <see cref="IStoredFile.Key"/> or
/// <see cref="IStoredFolder.Key"/>.
/// </param>
/// <param name="Files">The Markdown files listed, by key.</param>
internal sealed record StoredFolderListing(IStoredFolder Folder, IReadOnlyList<FolderEntry> Entries, IReadOnlyDictionary<string, IStoredFile> Files)
{
    /// <summary>
    /// Reads the folder and what is under it, with the rules of <see cref="FolderScanner"/>: hidden entries and
    /// dependency folders left out, down to <see cref="FolderScanner.MaxDepth"/> levels and
    /// <see cref="FolderScanner.MaxEntries"/> entries.
    /// </summary>
    /// <exception cref="IOException">The folder could not be listed.</exception>
    public static async Task<StoredFolderListing> ReadAsync(IStoredFolder folder, CancellationToken cancellationToken = default)
    {
        var files = new Dictionary<string, IStoredFile>(StringComparer.Ordinal);
        var budget = new Budget(FolderScanner.MaxEntries);
        var entries = await ListAsync(folder, 0, files, budget, cancellationToken, isRoot: true);
        return new StoredFolderListing(folder, entries, files);
    }

    private static async Task<List<FolderEntry>> ListAsync(
        IStoredFolder folder, int depth, Dictionary<string, IStoredFile> files, Budget budget, CancellationToken cancellationToken, bool isRoot = false)
    {
        var entries = new List<FolderEntry>();
        if (depth > FolderScanner.MaxDepth || budget.Left <= 0)
        {
            return entries;
        }
        StoredFolderItems items;
        try
        {
            items = await folder.ListAsync(cancellationToken);
        }
        catch (IOException) when (!isRoot)
        {
            // A folder below the root that cannot be read is left out, as FolderScanner leaves one out.
            return entries;
        }
        foreach (var child in items.Folders.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (budget.Left <= 0 || !FolderScanner.IsListedFolder(child.Name))
            {
                continue;
            }
            var below = await ListAsync(child, depth + 1, files, budget, cancellationToken);
            if (below.Count > 0)
            {
                entries.Add(new FolderEntry(child.Name, child.Key, true, below));
                budget.Left--;
            }
        }
        foreach (var file in items.Files.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (budget.Left <= 0)
            {
                break;
            }
            if (FolderScanner.IsListedFile(file.Name))
            {
                files[file.Key] = file;
                entries.Add(new FolderEntry(file.Name, file.Key, false, []));
                budget.Left--;
            }
        }
        return entries;
    }

    private sealed class Budget(int left)
    {
        public int Left { get; set; } = left;
    }
}
