using PolhemMd.Documents;

namespace PolhemMd.UnitTests.Documents;

/// <summary>A file without a path, as the system hands one to the app, kept in memory.</summary>
internal sealed class MemoryStoredFile(string name, byte[] bytes, string? bookmark = "bookmark") : IStoredFile
{
    public string Name => name;

    public string Key { get; init; } = $"memory:{name}";

    public string? Bookmark => bookmark;

    public bool CanWrite => true;

    public byte[] Bytes { get; private set; } = bytes;

    public int Writes { get; private set; }

    public Task<byte[]> ReadAsync(CancellationToken cancellationToken = default) => Task.FromResult(Bytes);

    public Task WriteAsync(byte[] bytes, CancellationToken cancellationToken = default)
    {
        Bytes = bytes;
        Writes++;
        return Task.CompletedTask;
    }
}
