namespace PolhemMd.Documents;

/// <summary>
/// Reports, after a short quiet time, that a file or anything under a folder changed on disk.
/// </summary>
/// <remarks>
/// Editors and sync clients often write a file in several steps (a temporary file, a rename, a time stamp), so the
/// events are gathered into one report instead of one per step. The report comes on a timer thread.
/// </remarks>
internal sealed class FileChangeWatcher : IDisposable
{
    private static readonly TimeSpan s_quietTime = TimeSpan.FromMilliseconds(300);

    private readonly FileSystemWatcher _watcher;
    private readonly Debouncer _debouncer;

    private FileChangeWatcher(FileSystemWatcher watcher, Action changed)
    {
        _watcher = watcher;
        _debouncer = new Debouncer(s_quietTime, changed);
        _watcher.Changed += OnEvent;
        _watcher.Created += OnEvent;
        _watcher.Deleted += OnEvent;
        _watcher.Renamed += OnEvent;
        // An overflow means events were lost, so something may have changed.
        _watcher.Error += (_, _) => _debouncer.Trigger();
        _watcher.EnableRaisingEvents = true;
    }

    /// <summary>
    /// Whether the system reports changes to files. iOS and the browser do not, and a watcher there throws
    /// <see cref="PlatformNotSupportedException"/>.
    /// </summary>
    public static bool IsSupported => !(OperatingSystem.IsIOS() || OperatingSystem.IsTvOS() || OperatingSystem.IsBrowser());

    /// <summary>
    /// Watches one file, including its replacement by a rename, as safe saves do. Returns <see langword="null"/> where
    /// the system reports no changes.
    /// </summary>
    public static FileChangeWatcher? ForFile(string path, Action changed)
    {
        if (!IsSupported)
        {
            return null;
        }
        var directory = Path.GetDirectoryName(path) ?? throw new ArgumentException("The path has no directory.", nameof(path));
        var watcher = new FileSystemWatcher(directory, Path.GetFileName(path))
        {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime,
        };
        return new FileChangeWatcher(watcher, changed);
    }

    /// <summary>
    /// Watches a folder and everything under it. Returns <see langword="null"/> where the system reports no changes.
    /// </summary>
    public static FileChangeWatcher? ForFolder(string path, Action changed)
    {
        if (!IsSupported)
        {
            return null;
        }
        var watcher = new FileSystemWatcher(path)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName,
        };
        return new FileChangeWatcher(watcher, changed);
    }

    private void OnEvent(object sender, FileSystemEventArgs e) => _debouncer.Trigger();

    public void Dispose()
    {
        _watcher.EnableRaisingEvents = false;
        _watcher.Dispose();
        _debouncer.Dispose();
    }
}
