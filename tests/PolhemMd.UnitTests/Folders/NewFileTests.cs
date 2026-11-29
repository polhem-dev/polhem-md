using PolhemMd.Folders;

namespace PolhemMd.UnitTests.Folders;

public sealed class NewFileTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [Theory(DisplayName = "A typed name becomes a Markdown file in the folder")]
    [InlineData("notes", "notes.md")]
    [InlineData("  notes  ", "notes.md")]
    [InlineData("notes.md", "notes.md")]
    [InlineData("notes.markdown", "notes.markdown")]
    [InlineData("v1.2", "v1.2.md")]
    public void Resolves(string typed, string fileName)
    {
        var (path, error) = NewFile.Resolve(_temp.Path, typed);

        Assert.Null(error);
        Assert.Equal(Path.Combine(Path.GetFullPath(_temp.Path), fileName), path);
    }

    [Theory(DisplayName = "A name that is empty, leaves the folder or has special characters is refused")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("..")]
    [InlineData("../outside")]
    [InlineData("sub/notes")]
    [InlineData("sub\\notes")]
    public void Refuses(string typed)
    {
        var (path, error) = NewFile.Resolve(_temp.Path, typed);

        Assert.Null(path);
        Assert.NotNull(error);
    }

    [Fact(DisplayName = "An existing file is not replaced")]
    public void KeepsExisting()
    {
        var existing = _temp.File("notes.md", "keep me");

        Assert.NotNull(NewFile.Resolve(_temp.Path, "notes").Error);
        Assert.Throws<IOException>(() => NewFile.Create(existing));
        Assert.Equal("keep me", File.ReadAllText(existing));
    }
}
