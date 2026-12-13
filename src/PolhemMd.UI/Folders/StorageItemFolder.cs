using Avalonia.Platform.Storage;
using PolhemMd.Documents;
using PolhemMd.Localization;

namespace PolhemMd.Folders;

/// <summary>
/// A folder the system's picker handed the app without a path, listed through Avalonia's storage item: a tree URI of
/// Android's Storage Access Framework, or a directory handle of the browser's File System Access API.
/// </summary>
internal sealed class StorageItemFolder : IStoredFolder
{
    private readonly IStorageFolder _folder;
    private readonly bool _canWrite;
    private readonly string? _name;

    private StorageItemFolder(IStorageFolder folder, string? bookmark, bool canWrite, string? name = null)
    {
        _folder = folder;
        Bookmark = bookmark;
        _canWrite = canWrite;
        _name = name;
    }

    public string Name => _name ?? _folder.Name;

    public string Key => _folder.Path.ToString();

    public string? Bookmark { get; }

    /// <summary>
    /// Wraps a picked folder, taking its bookmark where the system keeps one. On Android that also keeps the app's
    /// permission to the folder and everything in it across restarts.
    /// </summary>
    /// <param name="folder">The picked folder.</param>
    /// <param name="canWrite">Whether its files can be written in place, which a front end that cannot says.</param>
    public static async Task<StorageItemFolder> CreateAsync(IStorageFolder folder, bool canWrite = true) =>
        new(folder, folder is IStorageBookmarkItem { CanBookmark: true } item ? await item.SaveBookmarkAsync() : null, canWrite);

    /// <summary>Opens a folder again by the bookmark <see cref="CreateAsync"/> took, or <see langword="null"/> when it is gone.</summary>
    /// <param name="storage">The system's storage.</param>
    /// <param name="bookmark">The bookmark.</param>
    /// <param name="canWrite">Whether its files can be written in place.</param>
    /// <param name="name">
    /// The folder's name when it was picked. Android only tells a folder's name while it lets the app reach the folder, so
    /// a folder it no longer does is still called by its name.
    /// </param>
    public static async Task<StorageItemFolder?> OpenAsync(IStorageProvider storage, string bookmark, bool canWrite = true, string? name = null) =>
        await storage.OpenFolderBookmarkAsync(bookmark) is { } folder ? new StorageItemFolder(folder, bookmark, canWrite, name) : null;

    public async Task<StoredFolderItems> ListAsync(CancellationToken cancellationToken = default)
    {
        var folders = new List<IStoredFolder>();
        var files = new List<IStoredFile>();
        try
        {
            await foreach (var item in _folder.GetItemsAsync().WithCancellation(cancellationToken))
            {
                switch (item)
                {
                    case IStorageFolder folder:
                        folders.Add(new StorageItemFolder(folder, null, _canWrite));
                        break;
                    case IStorageFile file:
                        files.Add(StorageItemFile.InFolder(file, _canWrite));
                        break;
                }
            }
        }
        catch (Exception ex) when (ex is not (IOException or OperationCanceledException or OutOfMemoryException))
        {
            // Boundary: the platform's storage throws its own exceptions, such as Java's on Android, which the shared
            // code cannot name. They reach the listing as the IOException it catches for a folder that cannot be read,
            // with a message the user can read in place of the platform's own text.
            throw new IOException(Loc.T(nameof(Strings.Stored_ListFailed)), ex);
        }
        return new StoredFolderItems(folders, files);
    }
}
