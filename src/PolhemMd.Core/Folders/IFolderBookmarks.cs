namespace PolhemMd.Folders;

/// <summary>
/// Remembers a folder or a file so it can be found and read again in a later run, where the system keeps such records.
/// </summary>
internal interface IFolderBookmarks
{
    /// <summary>Makes a bookmark of the folder or file, or returns <see langword="null"/> where the system cannot.</summary>
    string? Create(string folder);

    /// <summary>
    /// Finds the bookmarked folder where it is now, and starts the access to it that lasts while the app runs. Returns
    /// <see langword="null"/> when the folder cannot be found.
    /// </summary>
    /// <param name="bookmark">A bookmark <see cref="Create"/> made.</param>
    /// <param name="isStale">Whether the bookmark should be made again, because the folder has moved since.</param>
    string? Resolve(string bookmark, out bool isStale);
}
