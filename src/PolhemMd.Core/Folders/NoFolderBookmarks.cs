namespace PolhemMd.Folders;

/// <summary>Bookmarks where the system keeps none: a folder is found again by its path alone.</summary>
internal sealed class NoFolderBookmarks : IFolderBookmarks
{
    /// <summary>The one instance; it keeps nothing.</summary>
    public static NoFolderBookmarks Instance { get; } = new();

    private NoFolderBookmarks()
    {
    }

    public string? Create(string folder) => null;

    public string? Resolve(string bookmark, out bool isStale)
    {
        isStale = false;
        return null;
    }
}
