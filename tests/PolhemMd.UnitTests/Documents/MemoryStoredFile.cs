using PolhemMd.Documents;

namespace PolhemMd.UnitTests.Documents;

/// <summary>A file without a path, as the system hands one to the app, kept in memory.</summary>
internal sealed class MemoryStoredFile(string name, byte[] bytes, string? bookmark = "bookmark") : IStoredFile
{
    public string Name => name;

    public string Key { get; init; } = $"memory:{name}";

    public string? Bookmark => bookmark;


    public byte[] Bytes { get; private set; } = bytes;

    public int Writes { get; private set; }

    /// <summary>Whether the file can be written in place.</summary>
    public bool CanWrite { get; init; } = true;

    /// <summary>Whether reading fails, as for a file that is gone.</summary>
    public bool FailReads { get; set; }

    /// <summary>Whether writing fails, as for a file the system no longer lets the app change.</summary>
    public bool FailWrites { get; set; }

    public Task<byte[]> ReadAsync(CancellationToken cancellationToken = default) =>
        FailReads ? throw new IOException("The file is gone.") : Task.FromResult(Bytes);

    public Task WriteAsync(byte[] bytes, CancellationToken cancellationToken = default)
    {
        if (FailWrites)
        {
            throw new IOException("Not allowed.");
        }
        Bytes = bytes;
        Writes++;
        return Task.CompletedTask;
    }
}
