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

        var bookmark = FolderBookmarks.Shared.Create(Path.Combine(_temp.Path, "notes"));
        var folder = FolderBookmarks.Shared.Resolve(bookmark!, out var isStale);

        Assert.NotNull(folder);
        Assert.False(isStale);
        Assert.True(File.Exists(Path.Combine(folder, "a.md")));
    }

    [Fact(DisplayName = "A bookmark found a second time gives the same folder")]
    public void ResolvedTwice()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Only macOS has bookmarks.");
        _temp.File(Path.Combine("notes", "a.md"), "a");
        var bookmark = FolderBookmarks.Shared.Create(Path.Combine(_temp.Path, "notes"))!;

        var first = FolderBookmarks.Shared.Resolve(bookmark, out _);
        var second = FolderBookmarks.Shared.Resolve(bookmark, out _);

        Assert.NotNull(first);
        Assert.Equal(first, second);
    }

    [Fact(DisplayName = "Other systems make no bookmark")]
    public void NoneElsewhere()
    {
        Assert.SkipWhen(OperatingSystem.IsMacOS(), "macOS has bookmarks.");

        Assert.Null(FolderBookmarks.Shared.Create(_temp.Path));
    }

    [Theory(DisplayName = "Text that is not a bookmark finds no folder")]
    [InlineData("not a bookmark")]
    [InlineData("AAAA")]
    [InlineData("%%%%")]
    public void NotABookmark(string bookmark)
    {
        Assert.Null(FolderBookmarks.Shared.Resolve(bookmark, out var isStale));
        Assert.False(isStale);
    }
}
