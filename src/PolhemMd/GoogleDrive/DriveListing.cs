using PolhemMd.Documents;
using PolhemMd.Folders;

namespace PolhemMd.GoogleDrive;

/// <summary>
/// What the explorer lists of a Drive folder open as a workspace: the Markdown files and subfolders the app may reach,
/// read again when asked.
/// </summary>
/// <param name="Folder">The folder.</param>
/// <param name="Entries">
/// The Markdown files and the subfolders that hold some, folders first and each group by name, as
/// <see cref="FolderScanner"/> lists a folder on this computer. Each entry's <see cref="FolderEntry.FullPath"/> is the
/// item's Drive ID.
/// </param>
/// <param name="Folders">The IDs of the folder and of every subfolder the app may reach, with Markdown files or not.</param>
/// <param name="Files">The Markdown files listed, by ID.</param>
internal sealed record DriveListing(
    DriveFolder Folder,
    IReadOnlyList<FolderEntry> Entries,
    IReadOnlySet<string> Folders,
    IReadOnlyDictionary<string, DriveFile> Files)
{
    /// <summary>
    /// Reads the folder and what is under it that the app may reach, down to <see cref="FolderScanner.MaxDepth"/> levels
    /// and <see cref="FolderScanner.MaxEntries"/> entries.
    /// </summary>
    /// <exception cref="DriveException">The folder is gone, or Drive could not be asked.</exception>
    public static async Task<DriveListing> ReadAsync(DriveClient client, string folderId, CancellationToken cancellationToken)
    {
        var folder = await client.FolderAsync(folderId, cancellationToken);
        var folders = new HashSet<string>(StringComparer.Ordinal) { folder.Id };
        var files = new Dictionary<string, DriveFile>(StringComparer.Ordinal);
        var budget = new Budget(FolderScanner.MaxEntries);
        var entries = await ListAsync(client, folder.Id, 0, folders, files, budget, cancellationToken);
        return new DriveListing(folder, entries, folders, files);
    }

    private static async Task<List<FolderEntry>> ListAsync(
        DriveClient client, string folderId, int depth, HashSet<string> folders, Dictionary<string, DriveFile> files, Budget budget, CancellationToken cancellationToken)
    {
        var entries = new List<FolderEntry>();
        if (depth > FolderScanner.MaxDepth || budget.Left <= 0)
        {
            return entries;
        }
        var children = await client.ChildrenAsync(folderId, cancellationToken);
        foreach (var child in children.Where(c => c.IsFolder && c.Id is not null && c.Name is not null).OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase))
        {
            // A folder that holds itself, as a shortcut loop would, is listed once.
            if (budget.Left <= 0 || !folders.Add(child.Id!))
            {
                continue;
            }
            var below = await ListAsync(client, child.Id!, depth + 1, folders, files, budget, cancellationToken);
            if (below.Count > 0)
            {
                entries.Add(new FolderEntry(child.Name!, child.Id!, true, below));
                budget.Left--;
            }
        }
        foreach (var child in children.Where(IsMarkdown).OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (budget.Left <= 0)
            {
                break;
            }
            var file = DriveClient.ToFile(child, child.Id!) with { Parent = folderId };
            files[file.Id] = file;
            entries.Add(new FolderEntry(file.Name, file.Id, false, []));
            budget.Left--;
        }
        return entries;
    }

    /// <summary>A Markdown file with content of its own: by its extension or the MIME type Drive gives a .md upload.</summary>
    private static bool IsMarkdown(DriveFileMetadata item) =>
        !item.IsFolder && item.Id is not null && item.Name is { } name && item.Revision is not null
            && !name.StartsWith('.')
            && (DocumentFile.IsMarkdownFile(name) || item.MimeType == DriveApp.MarkdownMimeType);

    private sealed class Budget(int left)
    {
        public int Left { get; set; } = left;
    }
}
