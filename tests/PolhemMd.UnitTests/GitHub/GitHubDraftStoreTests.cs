using PolhemMd.Documents;
using PolhemMd.GitHub;

namespace PolhemMd.UnitTests.GitHub;

public sealed class GitHubDraftStoreTests : IDisposable
{
    private static readonly GitHubFile s_file = new("Octo", "Notes", "main", "docs/a.md");

    private readonly TempDirectory _temp = new();
    private readonly GitHubDraftStore _store;

    public GitHubDraftStoreTests() =>
        _store = new GitHubDraftStore(Path.Combine(_temp.Path, "Drafts"), Path.Combine(_temp.Path, "Backups"));

    public void Dispose() => _temp.Dispose();

    [Fact(DisplayName = "A draft keeps the user's text with the file as it was read, until it is deleted")]
    public void RoundTrip()
    {
        var original = new GitHubFileContent(s_file, new DocumentText("old\r\n", true), "blob1", "head1");

        _store.Save(original, "new\r\n");
        var draft = _store.Load(s_file);

        Assert.NotNull(draft);
        Assert.Equal(original, draft.Value.Original);
        Assert.Equal("new\r\n", draft.Value.Text);

        _store.Delete(s_file);
        Assert.Null(_store.Load(s_file));
    }

    [Fact(DisplayName = "A draft belongs to its repository whatever the case of its names, but not to another branch or path")]
    public void DraftKeys()
    {
        _store.Save(new GitHubFileContent(s_file, new DocumentText("old", false), "blob1", "head1"), "new");

        Assert.NotNull(_store.Load(s_file with { Owner = "octo", Repository = "notes" }));
        Assert.Null(_store.Load(s_file with { Branch = "Main" }));
        Assert.Null(_store.Load(s_file with { Path = "docs/A.md" }));
    }

    [Fact(DisplayName = "Deleting a draft that is not there does nothing")]
    public void DeleteMissing()
    {
        _store.Delete(s_file);

        Assert.Null(_store.Load(s_file));
    }

    [Fact(DisplayName = "A backup is a new Markdown file named after the repository and the file, never over another")]
    public void Backups()
    {
        var now = new DateTimeOffset(2026, 12, 2, 10, 30, 0, TimeSpan.Zero);

        var first = _store.Backup(s_file, new DocumentText("mine", true), now);
        var second = _store.Backup(s_file, new DocumentText("mine again", false), now);

        Assert.NotEqual(first, second);
        Assert.StartsWith("Notes a ", Path.GetFileName(first), StringComparison.Ordinal);
        Assert.EndsWith(".md", first, StringComparison.Ordinal);
        Assert.Equal(new DocumentText("mine", true), DocumentFile.Read(first));
        Assert.Equal(new DocumentText("mine again", false), DocumentFile.Read(second));
    }
}
