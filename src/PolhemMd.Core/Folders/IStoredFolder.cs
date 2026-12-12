using PolhemMd.Documents;

namespace PolhemMd.Folders;

/// <summary>
/// A folder the system hands the app without a path, such as one picked through Android's Storage Access Framework or
/// a directory handle of the browser's File System Access API. The app lists it only through the system.
/// </summary>
internal interface IStoredFolder
{
    /// <summary>The folder's name.</summary>
    string Name { get; }

    /// <summary>What tells the folder apart from any other while the app runs, such as its content URI.</summary>
    string Key { get; }

    /// <summary>
    /// What finds the folder again in a later run, kept with the recent workspaces; <see langword="null"/> where the
    /// system keeps nothing of the kind.
    /// </summary>
    string? Bookmark { get; }

    /// <summary>Lists the folders and files directly in the folder.</summary>
    Task<StoredFolderItems> ListAsync(CancellationToken cancellationToken = default);
}
