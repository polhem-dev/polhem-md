using PolhemMd.Documents;

namespace PolhemMd.UnitTests.Documents;

/// <summary>The texts kept for the next run of the web app, one file each in a folder.</summary>
public sealed class UnsavedTextStoreTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact(DisplayName = "Kept texts come back in the order they were kept, and a deleted one does not")]
    public void KeepsAndDeletes()
    {
        var store = new UnsavedTextStore(Path.Combine(_temp.Path, "Unsaved"));
        Assert.Empty(store.LoadAll());

        store.Save(new UnsavedText { Id = "b", Name = "notes.md", Saved = "old", Text = "new", Kept = new DateTimeOffset(2026, 12, 14, 10, 1, 0, TimeSpan.Zero) });
        store.Save(new UnsavedText { Id = "a", Text = "draft", Kept = new DateTimeOffset(2026, 12, 14, 10, 0, 0, TimeSpan.Zero) });

        var texts = store.LoadAll();
        Assert.Equal(["a", "b"], texts.Select(t => t.Id));
        Assert.Null(texts[0].Name);
        Assert.Equal(("notes.md", "old", "new"), (texts[1].Name, texts[1].Saved, texts[1].Text));

        store.Delete("a");
        store.Delete("missing");
        Assert.Equal("b", Assert.Single(store.LoadAll()).Id);
    }

    [Fact(DisplayName = "A kept file that cannot be read, or that names another ID, is left out")]
    public void SkipsBadFiles()
    {
        var folder = Path.Combine(_temp.Path, "Unsaved");
        var store = new UnsavedTextStore(folder);
        store.Save(new UnsavedText { Id = "good", Text = "text" });
        File.WriteAllText(Path.Combine(folder, "broken.json"), "{ not json");
        File.WriteAllText(Path.Combine(folder, "other.json"), """{"id":"good","text":"copy"}""");

        Assert.Equal("text", Assert.Single(store.LoadAll()).Text);
    }

    [Fact(DisplayName = "The file a kept text was read from reads as it was and cannot be written")]
    public async Task KeptFile()
    {
        var file = new KeptStoredFile("notes.md", "# Notes");

        Assert.False(file.CanWrite);
        Assert.Null(file.Bookmark);
        Assert.Equal("# Notes", (await MarkdownDocument.LoadStoredAsync(file, TestContext.Current.CancellationToken)).Text);
        await Assert.ThrowsAsync<NotSupportedException>(() => file.WriteAsync([], TestContext.Current.CancellationToken));
    }
}
