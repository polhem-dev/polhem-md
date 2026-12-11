using System.Runtime.Versioning;
using Foundation;
using PolhemMd.Folders;

namespace PolhemMd;

/// <summary>
/// Bookmarks of the files and folders picked in the Files app. iOS lets the app read a picked item by its path only
/// while it holds the item's security-scoped access, which a bookmark carries; resolving one starts that access.
/// </summary>
[SupportedOSPlatform("ios")]
internal sealed class IosFolderBookmarks : IFolderBookmarks
{
    // Avalonia's bookmarks start with this header, padded to 16 bytes, before the system's bookmark data.
    private static readonly byte[] s_avaloniaHeader = "ava.v1.ios"u8.ToArray();
    private const int AvaloniaHeaderLength = 16;

    // NOTE: the resolved addresses are kept, and their access never stopped, while the app runs. A document reads and
    // writes its file by path for as long as it is open, and iOS lets it only while the access lasts.
    private readonly Dictionary<string, NSUrl> _accessed = [];
    private readonly Lock _lock = new();

    public string? Create(string folder)
    {
        var path = Path.GetFullPath(folder);
        NSUrl url;
        lock (_lock)
        {
            url = _accessed.GetValueOrDefault(path) ?? NSUrl.CreateFileUrl(path, Directory.Exists(path), null);
        }
        using var data = url.CreateBookmarkData(NSUrlBookmarkCreationOptions.SuitableForBookmarkFile, [], null, out var error);
        return error is null && data is not null ? Convert.ToBase64String(data.ToArray()) : null;
    }

    public string? Resolve(string bookmark, out bool isStale)
    {
        isStale = false;
        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(bookmark);
        }
        catch (FormatException)
        {
            return null;
        }
        if (bytes.Length > AvaloniaHeaderLength && bytes.AsSpan().StartsWith(s_avaloniaHeader))
        {
            bytes = bytes[AvaloniaHeaderLength..];
        }
        using var data = NSData.FromArray(bytes);
        var url = NSUrl.FromBookmarkData(data, NSUrlBookmarkResolutionOptions.WithoutUI, null, out isStale, out var error);
        if (error is not null || url?.Path is not { } found)
        {
            return null;
        }
        // An item inside the app's own container needs no access, and starting it returns false there.
        _ = url.StartAccessingSecurityScopedResource();
        found = Path.GetFullPath(found);
        lock (_lock)
        {
            _accessed[found] = url;
        }
        return found;
    }
}
