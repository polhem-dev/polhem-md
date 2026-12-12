using PolhemMd.Settings;

namespace PolhemMd.UnitTests.Settings;

/// <summary>A folder kept somewhere that outlives it, as the browser keeps the app's data in IndexedDB.</summary>
public sealed class FolderMirrorTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact(DisplayName = "The mirror's files are written into the folder, and a path leading out of it is not")]
    public async Task Restores()
    {
        var folder = Path.Combine(_temp.Path, "data");
        var mirror = new MemoryMirror { ["settings.json"] = "{}"u8.ToArray(), ["Chats/a.json"] = "[]"u8.ToArray(), ["../out.txt"] = "x"u8.ToArray() };

        await new FolderMirror(folder, mirror).RestoreAsync();

        Assert.Equal("{}", File.ReadAllText(Path.Combine(folder, "settings.json")));
        Assert.Equal("[]", File.ReadAllText(Path.Combine(folder, "Chats", "a.json")));
        Assert.False(File.Exists(Path.Combine(_temp.Path, "out.txt")));
    }

    [Fact(DisplayName = "Files added or changed are copied to the mirror, files deleted are removed, and unchanged ones are left")]
    public async Task Syncs()
    {
        var folder = Path.Combine(_temp.Path, "data");
        var mirror = new MemoryMirror { ["settings.json"] = "{}"u8.ToArray(), ["old.txt"] = "old"u8.ToArray() };
        var data = new FolderMirror(folder, mirror);
        await data.SyncAsync();
        Assert.Empty(mirror.Puts);

        await data.RestoreAsync();
        File.WriteAllText(Path.Combine(folder, "settings.json"), "{\"a\":1}");
        Directory.CreateDirectory(Path.Combine(folder, "Chats"));
        File.WriteAllText(Path.Combine(folder, "Chats", "b.json"), "[]");
        File.Delete(Path.Combine(folder, "old.txt"));
        await data.SyncAsync();

        Assert.Equal(["Chats/b.json", "settings.json"], mirror.Puts.Order(StringComparer.Ordinal));
        Assert.Equal("{\"a\":1}", System.Text.Encoding.UTF8.GetString(mirror["settings.json"]));
        Assert.False(mirror.ContainsKey("old.txt"));

        mirror.Puts.Clear();
        await data.SyncAsync();
        Assert.Empty(mirror.Puts);
    }

    private sealed class MemoryMirror : Dictionary<string, byte[]>, IFileMirror
    {
        public List<string> Puts { get; } = [];

        public Task<IReadOnlyDictionary<string, byte[]>> LoadAsync() => Task.FromResult<IReadOnlyDictionary<string, byte[]>>(new Dictionary<string, byte[]>(this));

        public Task PutAsync(string path, byte[] bytes)
        {
            Puts.Add(path);
            this[path] = bytes;
            return Task.CompletedTask;
        }

        public Task DeleteAsync(string path)
        {
            Remove(path);
            return Task.CompletedTask;
        }
    }
}
