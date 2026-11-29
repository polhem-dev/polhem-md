using PolhemMd.AI;

namespace PolhemMd.UnitTests.AI;

public sealed class AiTextStoreTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact(DisplayName = "Kept AI text loads back only for the text it was saved with")]
    public void MatchesText()
    {
        var store = new AiTextStore(Path.Combine(_temp.Path, "AI Text"));
        var document = Path.Combine(_temp.Path, "notes.md");

        store.Save(document, "Hello, world.", [(0, 5), (7, 5)]);

        Assert.Equal([(0, 5), (7, 5)], store.Load(document, "Hello, world."));
        Assert.Empty(store.Load(document, "Hello, there."));
        Assert.Empty(store.Load(Path.Combine(_temp.Path, "other.md"), "Hello, world."));
    }

    [Fact(DisplayName = "Saving no AI text removes what was kept, and an unreadable file loads nothing")]
    public void EmptyAndUnreadable()
    {
        var store = new AiTextStore(Path.Combine(_temp.Path, "AI Text"));
        var document = Path.Combine(_temp.Path, "notes.md");
        store.Save(document, "text", [(0, 4)]);

        store.Save(document, "text", []);
        Assert.False(File.Exists(store.PathFor(document)));

        Directory.CreateDirectory(store.Folder);
        File.WriteAllText(store.PathFor(document), "[1, 2");
        Assert.Empty(store.Load(document, "text"));
    }
}
