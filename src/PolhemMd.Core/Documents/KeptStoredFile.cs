using System.Text;

namespace PolhemMd.Documents;

/// <summary>
/// The file a kept text was read from, after a reload took the page's access to it: it reads as the text it had, and
/// cannot be written, so saving asks for a new file (polhem-dev/polhem-md#304).
/// </summary>
internal sealed class KeptStoredFile(string name, string text) : IStoredFile
{
    /// <inheritdoc/>
    public string Name { get; } = name;

    /// <inheritdoc/>
    public string Key { get; } = "kept:" + Guid.NewGuid().ToString("N");

    /// <inheritdoc/>
    public string? Bookmark => null;

    /// <inheritdoc/>
    public bool CanWrite => false;

    /// <inheritdoc/>
    public Task<byte[]> ReadAsync(CancellationToken cancellationToken = default) => Task.FromResult(Encoding.UTF8.GetBytes(text));

    /// <inheritdoc/>
    public Task WriteAsync(byte[] bytes, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("A kept file cannot be written; it is saved as a new file.");
}
