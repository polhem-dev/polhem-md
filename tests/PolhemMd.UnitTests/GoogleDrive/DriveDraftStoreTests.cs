using PolhemMd.Documents;
using PolhemMd.GoogleDrive;

namespace PolhemMd.UnitTests.GoogleDrive;

public sealed class DriveDraftStoreTests : IDisposable
{
    private static readonly DriveFile s_file = new("file-1", "notes.md", "rev1");

    private readonly TempDirectory _temp = new();
    private readonly DriveDraftStore _store;

    public DriveDraftStoreTests() =>
        _store = new DriveDraftStore(Path.Combine(_temp.Path, "Drafts"), Path.Combine(_temp.Path, "Backups"));

    public void Dispose() => _temp.Dispose();

    [Fact(DisplayName = "A draft keeps the user's text with the file as it was read, byte order mark and line ends included, until it is deleted")]
    public void RoundTrip()
    {
        var original = new DriveFileContent(s_file, new DocumentText("old\r\n", true));

        _store.Save(original, "new\r\n");
        var draft = _store.Load("file-1");

        Assert.NotNull(draft);
        Assert.Equal(original, draft.Value.Original);
        Assert.Equal("new\r\n", draft.Value.Text);
        Assert.Null(_store.Load("file-2"));

        _store.Delete("file-1");
        Assert.Null(_store.Load("file-1"));
    }

    [Fact(DisplayName = "A backup is a new Markdown file named after the Drive file, which never takes the place of an earlier one")]
    public void Backups()
    {
        var now = new DateTimeOffset(2026, 12, 1, 9, 30, 0, TimeSpan.Zero);

        var first = _store.Backup(s_file, new DocumentText("a", false), now);
        var second = _store.Backup(s_file, new DocumentText("b", true), now);

        Assert.NotEqual(first, second);
        Assert.StartsWith("notes ", Path.GetFileName(first), StringComparison.Ordinal);
        Assert.Equal(".md", Path.GetExtension(first));
        Assert.Equal("a", File.ReadAllText(first));
        Assert.Equal([0xEF, 0xBB, 0xBF, (byte)'b'], File.ReadAllBytes(second));
    }
}
