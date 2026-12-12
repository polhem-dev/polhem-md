namespace PolhemMd.Settings;

/// <summary>
/// Keeps a folder in an <see cref="IFileMirror"/>, where the folder itself is lost when the app ends, as the browser's
/// in-memory file system is: the files are put back before the app reads them, and what changed is copied over each
/// time <see cref="SyncAsync"/> runs.
/// </summary>
internal sealed class FolderMirror(string folder, IFileMirror mirror)
{
    private Dictionary<string, (long Length, DateTime Written)> _known = new(StringComparer.Ordinal);

    /// <summary>Writes the files kept in the mirror into the folder, and takes them as the state the mirror has.</summary>
    public async Task RestoreAsync()
    {
        foreach (var (path, bytes) in await mirror.LoadAsync())
        {
            var full = Path.GetFullPath(Path.Combine(folder, path));
            // A path from the mirror that leads out of the folder is not written.
            if (!full.StartsWith(Path.GetFullPath(folder) + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                continue;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            await File.WriteAllBytesAsync(full, bytes);
        }
        _known = Scan();
    }

    /// <summary>Copies the files added or changed since the last run to the mirror, and removes the ones deleted.</summary>
    public async Task SyncAsync()
    {
        var now = Scan();
        foreach (var (path, state) in now)
        {
            if (!_known.TryGetValue(path, out var before) || before != state)
            {
                await mirror.PutAsync(path, await File.ReadAllBytesAsync(Path.Combine(folder, path)));
            }
        }
        foreach (var path in _known.Keys.Where(path => !now.ContainsKey(path)))
        {
            await mirror.DeleteAsync(path);
        }
        _known = now;
    }

    private Dictionary<string, (long Length, DateTime Written)> Scan()
    {
        var files = new Dictionary<string, (long, DateTime)>(StringComparer.Ordinal);
        if (!Directory.Exists(folder))
        {
            return files;
        }
        foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*", SearchOption.AllDirectories))
        {
            var path = Path.GetRelativePath(folder, file.FullName).Replace(Path.DirectorySeparatorChar, '/');
            files[path] = (file.Length, file.LastWriteTimeUtc);
        }
        return files;
    }
}
