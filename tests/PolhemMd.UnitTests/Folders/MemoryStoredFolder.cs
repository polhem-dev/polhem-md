using PolhemMd.Documents;
using PolhemMd.Folders;
using PolhemMd.UnitTests.Documents;

namespace PolhemMd.UnitTests.Folders;

/// <summary>A folder without a path, as the system hands one to the app, kept in memory.</summary>
internal sealed class MemoryStoredFolder(string name, string key, string? bookmark = null) : IStoredFolder
{
    private readonly List<IStoredFolder> _folders = [];
    private readonly List<IStoredFile> _files = [];

    public string Name => name;

    public string Key => key;

    public string? Bookmark => bookmark;

    /// <summary>Whether listing the folder fails, as one the system no longer lets the app read.</summary>
    public bool Fails { get; init; }

    public MemoryStoredFolder Folder(string folderName, bool fails = false)
    {
        var folder = new MemoryStoredFolder(folderName, $"{key}/{folderName}") { Fails = fails };
        _folders.Add(folder);
        return folder;
    }

    public MemoryStoredFolder File(string fileName)
    {
        _files.Add(new MemoryStoredFile(fileName, []) { Key = $"{key}/{fileName}" });
        return this;
    }

    public Task<StoredFolderItems> ListAsync(CancellationToken cancellationToken = default) =>
        Fails ? throw new IOException("Not allowed.") : Task.FromResult(new StoredFolderItems(_folders, _files));
}
