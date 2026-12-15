using PolhemMd.Folders;

namespace PolhemMd.Views;

/// <summary>
/// Searching a folder on Google Drive open as the workspace: its files are named by their Drive IDs, and their texts
/// come from the window, which reads them from Drive or from the tabs that have changes not yet uploaded.
/// </summary>
internal sealed partial class FolderSearchPanel
{
    // The names of a Drive workspace's files and of the folders they are in, by Drive ID; null for any other workspace.
    private Dictionary<string, (string Name, string Folder)>? _driveNames;

    /// <summary>
    /// Makes the reader of a Drive workspace's texts for one search, by Drive ID, as things are when the search starts;
    /// <see langword="null"/> leaves a Drive workspace to the open tabs.
    /// </summary>
    public Func<Func<string, CancellationToken, Task<string?>>>? DriveReader { get; set; }

    private void SetDriveNames(IReadOnlyList<FolderEntry>? entries)
    {
        if (entries is null)
        {
            _driveNames = null;
            return;
        }
        _driveNames = new Dictionary<string, (string, string)>(StringComparer.Ordinal);
        Add(entries, string.Empty);

        void Add(IReadOnlyList<FolderEntry> list, string folder)
        {
            foreach (var entry in list)
            {
                if (entry.IsDirectory)
                {
                    Add(entry.Children, folder.Length == 0 ? entry.Name : $"{folder}/{entry.Name}");
                }
                else
                {
                    _driveNames[entry.FullPath] = (entry.Name, folder);
                }
            }
        }
    }

    /// <summary>The name a file of the workspace is shown by: its file name, or a Drive file's name.</summary>
    private string FileName(string key) =>
        _driveNames?.GetValueOrDefault(key).Name ?? Path.GetFileName(key);

    /// <summary>The tip of a file of the workspace: its full path, or a Drive file's folder and name.</summary>
    private string FileTip(string key)
    {
        if (_driveNames is null || !_driveNames.TryGetValue(key, out var drive))
        {
            return key;
        }
        return drive.Folder.Length == 0 ? drive.Name : $"{drive.Folder}/{drive.Name}";
    }
}
