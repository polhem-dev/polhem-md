namespace PolhemMd.Documents;

/// <summary>
/// A file the system hands the app without a path, such as a document picked through Android's Storage Access Framework
/// or the browser's File System Access API. The app reads and writes it only through the system.
/// </summary>
internal interface IStoredFile
{
    /// <summary>The file's name, with its extension.</summary>
    string Name { get; }

    /// <summary>
    /// What finds the file again in a later run, kept with the recent documents; <see langword="null"/> where the system
    /// keeps nothing of the kind.
    /// </summary>
    string? Bookmark { get; }

    /// <summary>Reads the file's bytes.</summary>
    Task<byte[]> ReadAsync(CancellationToken cancellationToken = default);

    /// <summary>Replaces the file's bytes with <paramref name="bytes"/>.</summary>
    Task WriteAsync(byte[] bytes, CancellationToken cancellationToken = default);
}
