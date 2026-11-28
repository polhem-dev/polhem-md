using PolhemMd.Folders;

namespace PolhemMd.UnitTests.Folders;

public sealed class FolderScannerTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact(DisplayName = "Only Markdown files and the folders holding them are listed, folders first and by name")]
    public void ListsMarkdownOnly()
    {
        _temp.File("b.md", "");
        _temp.File("A.markdown", "");
        _temp.File("image.png", "");
        _temp.File(Path.Combine("docs", "guide.md"), "");
        _temp.File(Path.Combine("assets", "logo.svg"), "");

        var entries = FolderScanner.Scan(_temp.Path);

        Assert.Equal(["docs", "A.markdown", "b.md"], entries.Select(e => e.Name));
        Assert.True(entries[0].IsDirectory);
        Assert.Equal(["guide.md"], entries[0].Children.Select(e => e.Name));
    }

    [Fact(DisplayName = "Hidden entries and dependency folders are left out")]
    public void SkipsHiddenAndDependencies()
    {
        _temp.File(".hidden.md", "");
        _temp.File(Path.Combine(".git", "notes.md"), "");
        _temp.File(Path.Combine("node_modules", "pkg", "README.md"), "");
        _temp.File("visible.md", "");

        var entries = FolderScanner.Scan(_temp.Path);

        Assert.Equal(["visible.md"], entries.Select(e => e.Name));
    }

    [Fact(DisplayName = "A folder that does not exist lists nothing")]
    public void MissingFolder() => Assert.Empty(FolderScanner.Scan(Path.Combine(_temp.Path, "missing")));
}
