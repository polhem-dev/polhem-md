using PolhemMd.Folders;

namespace PolhemMd.UnitTests.Folders;

public sealed class FolderBookmarksTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact(DisplayName = "A bookmark finds its folder again")]
    public void RoundTrip()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Only macOS has bookmarks.");
        _temp.File(Path.Combine("notes", "a.md"), "a");

        var bookmark = FolderBookmarks.Create(Path.Combine(_temp.Path, "notes"));
        var folder = FolderBookmarks.Resolve(bookmark!, out var isStale);

        Assert.NotNull(folder);
        Assert.False(isStale);
        Assert.True(File.Exists(Path.Combine(folder, "a.md")));
    }

    [Fact(DisplayName = "Other systems make no bookmark")]
    public void NoneElsewhere()
    {
        Assert.SkipWhen(OperatingSystem.IsMacOS(), "macOS has bookmarks.");

        Assert.Null(FolderBookmarks.Create(_temp.Path));
    }

    [Theory(DisplayName = "Text that is not a bookmark finds no folder")]
    [InlineData("not a bookmark")]
    [InlineData("AAAA")]
    public void NotABookmark(string bookmark)
    {
        Assert.Null(FolderBookmarks.Resolve(bookmark, out var isStale));
        Assert.False(isStale);
    }
}
