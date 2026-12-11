using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace PolhemMd.Folders;

/// <summary>
/// Remembers a folder or a file on macOS as a security-scoped bookmark, which finds it again after it is moved or
/// renamed, and which lets a sandboxed app read it again in a later run.
/// </summary>
/// <remarks>Other systems have no bookmarks: <see cref="Create"/> returns <see langword="null"/> there.</remarks>
internal sealed partial class FolderBookmarks : IFolderBookmarks
{
    /// <summary>The bookmarks of this computer, which the whole app shares.</summary>
    public static FolderBookmarks Shared { get; } = new();

    private const string CoreFoundationLibrary = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

    private const nuint BookmarkCreationWithSecurityScope = 1 << 11;
    private const nuint BookmarkResolutionWithoutUI = 1 << 8;
    private const nuint BookmarkResolutionWithSecurityScope = 1 << 10;

    // NOTE: the resolved addresses are kept, and their access never stopped, while the app runs. The sidebar reads and
    // watches the folder for as long as a window shows it, and a sandbox lets it only while the access lasts.
    private static readonly Dictionary<string, IntPtr> s_accessed = [];
    private static readonly Lock s_lock = new();

    /// <summary>Makes a bookmark of the folder or file, or returns <see langword="null"/> where the system cannot.</summary>
    public string? Create(string folder)
    {
        if (!OperatingSystem.IsMacOS())
        {
            return null;
        }
        var url = CreateUrl(Path.GetFullPath(folder));
        if (url == IntPtr.Zero)
        {
            return null;
        }
        try
        {
            var data = CFURLCreateBookmarkData(IntPtr.Zero, url, BookmarkCreationWithSecurityScope, IntPtr.Zero, IntPtr.Zero, out var error);
            ReleaseIfSet(error);
            if (data == IntPtr.Zero)
            {
                return null;
            }
            try
            {
                return Convert.ToBase64String(ReadData(data));
            }
            finally
            {
                CFRelease(data);
            }
        }
        finally
        {
            CFRelease(url);
        }
    }

    /// <summary>
    /// Finds the bookmarked folder where it is now, and starts the access to it that lasts while the app runs. Returns
    /// <see langword="null"/> when the folder cannot be found.
    /// </summary>
    /// <param name="bookmark">A bookmark <see cref="Create"/> made.</param>
    /// <param name="isStale">Whether the bookmark should be made again, because the folder has moved since.</param>
    public string? Resolve(string bookmark, out bool isStale)
    {
        isStale = false;
        if (!OperatingSystem.IsMacOS())
        {
            return null;
        }
        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(bookmark);
        }
        catch (FormatException)
        {
            return null;
        }
        var data = CFDataCreate(IntPtr.Zero, bytes, bytes.Length);
        IntPtr url;
        byte stale;
        try
        {
            url = CFURLCreateByResolvingBookmarkData(
                IntPtr.Zero, data, BookmarkResolutionWithoutUI | BookmarkResolutionWithSecurityScope, IntPtr.Zero, IntPtr.Zero, out stale, out var error);
            ReleaseIfSet(error);
        }
        finally
        {
            CFRelease(data);
        }
        if (url == IntPtr.Zero)
        {
            return null;
        }
        isStale = stale != 0;
        if (GetPath(url) is not { } path)
        {
            CFRelease(url);
            return null;
        }
        lock (s_lock)
        {
            if (s_accessed.ContainsKey(path))
            {
                CFRelease(url);
            }
            else
            {
                // Outside a sandbox there is no access to start, and the call returns false; the folder is read all the same.
                _ = CFURLStartAccessingSecurityScopedResource(url);
                s_accessed[path] = url;
            }
        }
        return path;
    }

    [SupportedOSPlatform("macos")]
    private static IntPtr CreateUrl(string path)
    {
        var bytes = Encoding.UTF8.GetBytes(path);
        return CFURLCreateFromFileSystemRepresentation(IntPtr.Zero, bytes, bytes.Length, Directory.Exists(path) ? (byte)1 : (byte)0);
    }

    [SupportedOSPlatform("macos")]
    private static string? GetPath(IntPtr url)
    {
        // PATH_MAX on macOS, which a path the system hands back never exceeds.
        var buffer = new byte[1024];
        if (CFURLGetFileSystemRepresentation(url, 1, buffer, buffer.Length) == 0)
        {
            return null;
        }
        var length = Array.IndexOf(buffer, (byte)0);
        return Encoding.UTF8.GetString(buffer, 0, length < 0 ? buffer.Length : length);
    }

    [SupportedOSPlatform("macos")]
    private static byte[] ReadData(IntPtr data)
    {
        var bytes = new byte[checked((int)CFDataGetLength(data))];
        Marshal.Copy(CFDataGetBytePtr(data), bytes, 0, bytes.Length);
        return bytes;
    }

    [SupportedOSPlatform("macos")]
    private static void ReleaseIfSet(IntPtr cf)
    {
        if (cf != IntPtr.Zero)
        {
            CFRelease(cf);
        }
    }

    [LibraryImport(CoreFoundationLibrary)]
    [SupportedOSPlatform("macos")]
    private static partial IntPtr CFURLCreateFromFileSystemRepresentation(IntPtr allocator, [In] byte[] buffer, nint length, byte isDirectory);

    [LibraryImport(CoreFoundationLibrary)]
    [SupportedOSPlatform("macos")]
    private static partial byte CFURLGetFileSystemRepresentation(IntPtr url, byte resolveAgainstBase, [Out] byte[] buffer, nint maxLength);

    [LibraryImport(CoreFoundationLibrary)]
    [SupportedOSPlatform("macos")]
    private static partial IntPtr CFURLCreateBookmarkData(
        IntPtr allocator, IntPtr url, nuint options, IntPtr resourceProperties, IntPtr relativeTo, out IntPtr error);

    [LibraryImport(CoreFoundationLibrary)]
    [SupportedOSPlatform("macos")]
    private static partial IntPtr CFURLCreateByResolvingBookmarkData(
        IntPtr allocator, IntPtr bookmark, nuint options, IntPtr relativeTo, IntPtr resourceProperties, out byte isStale, out IntPtr error);

    [LibraryImport(CoreFoundationLibrary)]
    [SupportedOSPlatform("macos")]
    private static partial byte CFURLStartAccessingSecurityScopedResource(IntPtr url);

    [LibraryImport(CoreFoundationLibrary)]
    [SupportedOSPlatform("macos")]
    private static partial IntPtr CFDataCreate(IntPtr allocator, [In] byte[] bytes, nint length);

    [LibraryImport(CoreFoundationLibrary)]
    [SupportedOSPlatform("macos")]
    private static partial nint CFDataGetLength(IntPtr data);

    [LibraryImport(CoreFoundationLibrary)]
    [SupportedOSPlatform("macos")]
    private static partial IntPtr CFDataGetBytePtr(IntPtr data);

    [LibraryImport(CoreFoundationLibrary)]
    [SupportedOSPlatform("macos")]
    private static partial void CFRelease(IntPtr cf);
}
