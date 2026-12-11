using PolhemMd.Settings;

namespace PolhemMd.Folders;

/// <summary>
/// Which folders the app may read beside the files the user opened. In the App Sandbox a file the user opens lets the app
/// read that file alone, so the images and linked files beside it wait until the user allows their folder; the folders
/// allowed are kept as bookmarks, so each is asked for once. Outside a sandbox every folder is readable as it always was.
/// </summary>
internal sealed class FolderAccess(AppSettings settings, IFolderBookmarks bookmarks, Action save)
{
    /// <summary>How many allowed folders are kept; the one allowed longest ago goes first.</summary>
    internal const int MaxKept = 20;

    private bool _restored;

    /// <summary>Whether the app runs in the App Sandbox, which sets this variable for the app; tests set it.</summary>
    internal bool IsSandboxed { get; set; } = Environment.GetEnvironmentVariable("APP_SANDBOX_CONTAINER_ID") is not null;

    /// <summary>Whether the files in the folder can be read, so its images and linked files need not wait.</summary>
    public bool CanRead(string folder)
    {
        if (!IsSandboxed)
        {
            return true;
        }
        Restore();
        try
        {
            using var entries = Directory.EnumerateFileSystemEntries(folder).GetEnumerator();
            _ = entries.MoveNext();
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
        catch (IOException)
        {
            // A folder that is gone has nothing to allow; reading its files fails on its own.
            return true;
        }
    }

    /// <summary>Keeps a folder the user just allowed in the folder picker, so a later run may read it too.</summary>
    public void Allow(string folder)
    {
        var path = System.IO.Path.GetFullPath(folder);
        if (bookmarks.Create(path) is not { } bookmark)
        {
            return;
        }
        var kept = settings.AllowedFolders;
        kept.RemoveAll(f => FilePaths.AreEqual(f.Path, path));
        kept.Insert(0, new AllowedFolder { Path = path, Bookmark = bookmark });
        if (kept.Count > MaxKept)
        {
            kept.RemoveRange(MaxKept, kept.Count - MaxKept);
        }
        save();
    }

    /// <summary>
    /// Finds the allowed folders through their bookmarks, once a run, which gives the app their access again. A folder
    /// no bookmark finds any more is let go.
    /// </summary>
    private void Restore()
    {
        if (_restored)
        {
            return;
        }
        _restored = true;
        var changed = false;
        var kept = settings.AllowedFolders;
        for (var i = kept.Count - 1; i >= 0; i--)
        {
            if (bookmarks.Resolve(kept[i].Bookmark, out var isStale) is not { } path)
            {
                kept.RemoveAt(i);
                changed = true;
                continue;
            }
            if (isStale && bookmarks.Create(path) is { } renewed)
            {
                kept[i].Bookmark = renewed;
                changed = true;
            }
            if (path != kept[i].Path)
            {
                kept[i].Path = path;
                changed = true;
            }
        }
        if (changed)
        {
            save();
        }
    }
}
