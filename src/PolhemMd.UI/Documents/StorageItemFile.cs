using Avalonia.Platform.Storage;
using PolhemMd.Localization;

namespace PolhemMd.Documents;

/// <summary>
/// A file the system's picker handed the app without a path, read and written through Avalonia's storage item: a
/// content URI of Android's Storage Access Framework, or a handle of the browser's File System Access API.
/// </summary>
internal sealed class StorageItemFile : IStoredFile
{
    private readonly IStorageFile _file;
    private readonly string? _name;

    private StorageItemFile(IStorageFile file, string? bookmark, bool canWrite, string? name = null)
    {
        _file = file;
        Bookmark = bookmark;
        CanWrite = canWrite;
        _name = name;
    }

    public string Name => _name ?? _file.Name;

    public string Key => _file.Path.ToString();

    public string? Bookmark { get; }

    public bool CanWrite { get; }

    /// <summary>
    /// Wraps a picked file, taking its bookmark where the system keeps one. On Android that also keeps the app's
    /// permission to the file across restarts.
    /// </summary>
    /// <param name="file">The picked file.</param>
    /// <param name="canWrite">Whether the file can be written in place, which a front end that cannot says.</param>
    public static async Task<StorageItemFile> CreateAsync(IStorageFile file, bool canWrite = true) =>
        new(file, file is IStorageBookmarkItem { CanBookmark: true } item ? await item.SaveBookmarkAsync() : null, canWrite);

    /// <summary>
    /// Wraps a file listed in a picked folder. It takes no bookmark of its own: the folder's permission covers it, and
    /// the system may refuse a lasting permission to the file alone.
    /// </summary>
    public static StorageItemFile InFolder(IStorageFile file, bool canWrite = true) => new(file, null, canWrite);

    /// <summary>Opens a file again by the bookmark <see cref="CreateAsync"/> took, or <see langword="null"/> when it is gone.</summary>
    /// <param name="storage">The system's storage.</param>
    /// <param name="bookmark">The bookmark.</param>
    /// <param name="canWrite">Whether the file can be written in place.</param>
    /// <param name="name">
    /// The file's name when it was picked. Android only tells a file's name while it lets the app reach the file, so a
    /// file it no longer does is still called by its name.
    /// </param>
    public static async Task<StorageItemFile?> OpenAsync(IStorageProvider storage, string bookmark, bool canWrite = true, string? name = null) =>
        await storage.OpenFileBookmarkAsync(bookmark) is { } file ? new StorageItemFile(file, bookmark, canWrite, name) : null;

    public async Task<byte[]> ReadAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await using var stream = await _file.OpenReadAsync();
            using var memory = new MemoryStream();
            await stream.CopyToAsync(memory, cancellationToken);
            return memory.ToArray();
        }
        catch (Exception ex) when (IsSystemFailure(ex))
        {
            // Boundary: the platform's storage throws its own exceptions, such as Java's on Android, which the shared
            // code cannot name. They reach the views as the IOException they catch for a file that cannot be read, with
            // a message the user can read in place of the platform's own text.
            throw new IOException(Loc.T(nameof(Strings.Stored_ReadFailed)), ex);
        }
    }

    public async Task WriteAsync(byte[] bytes, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var stream = await _file.OpenWriteAsync();
            // NOTE: a provider may open the file for writing without emptying it, so what is left past the new end is cut.
            // A file the browser downloads starts empty, and the download writer of Avalonia.Browser writes the cut as
            // the text "[object Object]", so a file that is not written in place is not cut.
            if (CanWrite && stream.CanSeek)
            {
                stream.SetLength(0);
            }
            await stream.WriteAsync(bytes, cancellationToken);
            await stream.FlushAsync(cancellationToken);
        }
        catch (Exception ex) when (IsSystemFailure(ex))
        {
            // Boundary: as in ReadAsync, the platform's exceptions become the IOException the views catch.
            throw new IOException(Loc.T(nameof(Strings.Stored_WriteFailed)), ex);
        }
    }

    private static bool IsSystemFailure(Exception ex) => ex is not (IOException or OperationCanceledException or OutOfMemoryException);
}
