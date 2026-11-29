using Microsoft.Extensions.AI;
using PolhemMd.AI;

namespace PolhemMd.UnitTests.AI;

public sealed class ChatHistoryStoreTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact(DisplayName = "A kept conversation loads back with its messages and tool calls")]
    public void RoundTrip()
    {
        var store = new ChatHistoryStore(Path.Combine(_temp.Path, "Chats"));
        var document = Path.Combine(_temp.Path, "notes.md");
        ChatMessage[] messages =
        [
            new(ChatRole.User, "Shorten it"),
            new(ChatRole.Assistant, [new FunctionCallContent("call-1", "propose_edits", new Dictionary<string, object?> { ["edits"] = "[]" })]),
            new(ChatRole.Tool, [new FunctionResultContent("call-1", "Showed 1 edit.")]),
            new(ChatRole.Assistant, "I proposed a shorter sentence."),
        ];

        store.Save(document, messages);
        var loaded = store.Load(document);

        Assert.NotNull(loaded);
        Assert.Equal(messages.Select(m => m.Role), loaded.Select(m => m.Role));
        Assert.Equal("I proposed a shorter sentence.", loaded[^1].Text);
        Assert.Equal("propose_edits", Assert.IsType<FunctionCallContent>(loaded[1].Contents[0]).Name);
        Assert.StartsWith(store.Folder, store.PathFor(document), StringComparison.Ordinal);
        Assert.DoesNotContain("notes", Path.GetFileName(store.PathFor(document)), StringComparison.Ordinal);
    }

    [Fact(DisplayName = "An empty conversation removes the one kept, and a document without one loads nothing")]
    public void EmptyRemoves()
    {
        var store = new ChatHistoryStore(Path.Combine(_temp.Path, "Chats"));
        var document = Path.Combine(_temp.Path, "notes.md");
        store.Save(document, [new(ChatRole.User, "Hi")]);

        store.Save(document, []);

        Assert.False(File.Exists(store.PathFor(document)));
        Assert.Null(store.Load(document));
        Assert.Null(store.Load(Path.Combine(_temp.Path, "other.md")));
    }

    [Fact(DisplayName = "A file that cannot be read, or that names another document, loads nothing")]
    public void Unreadable()
    {
        var store = new ChatHistoryStore(Path.Combine(_temp.Path, "Chats"));
        var document = Path.Combine(_temp.Path, "notes.md");
        Directory.CreateDirectory(store.Folder);

        File.WriteAllText(store.PathFor(document), "{ not json");
        Assert.Null(store.Load(document));

        File.WriteAllText(store.PathFor(document), """{ "documentPath": "/elsewhere.md", "messages": [] }""");
        Assert.Null(store.Load(document));
    }
}
