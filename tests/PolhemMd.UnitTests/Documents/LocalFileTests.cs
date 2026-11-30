using PolhemMd.Documents;

namespace PolhemMd.UnitTests.Documents;

public sealed class LocalFileTests
{
    [Fact(DisplayName = "A file address on this computer gives its full path")]
    public void Local()
    {
        var file = Path.Combine(Path.GetTempPath(), "notes", "a b.md");

        Assert.True(LocalFile.TryGetPath(new Uri(file), out var path));
        Assert.Equal(Path.GetFullPath(file), path);
    }

    [Theory(DisplayName = "A file address that names a share on another computer, in any spelling, is not a local file")]
    [InlineData("file://evil.example/share/x.md")]
    [InlineData("file:////evil.example/share/x.md")]
    [InlineData("file:///%2Fevil.example/share/x.md")]
    [InlineData("file:///%5Cevil.example/share/x.md")]
    public void Shares(string address)
    {
        Assert.False(LocalFile.TryGetPath(new Uri(address), out var path));
        Assert.Empty(path);
    }

    [Theory(DisplayName = "A link that hides a share's slashes, resolved against a folder, never gives a path on another computer")]
    [InlineData("/%2Fevil.example/share/x.md")]
    [InlineData("/%5Cevil.example/share/x.md")]
    [InlineData("//evil.example/share/x.md")]
    public void EscapedSlashes(string link)
    {
        var folder = PolhemMd.Views.DocumentWindow.FolderAddress(Path.GetTempPath());

        AssertNeverShare(new Uri(folder, link));
    }

    /// <summary>
    /// Asserts that an address is refused, or gives a path on this computer. On Windows a link from the root resolves
    /// against the document's drive, so <c>/%5Chost/share</c> names a folder on that drive, not a share.
    /// </summary>
    internal static void AssertNeverShare(Uri address)
    {
        if (!LocalFile.TryGetPath(address, out var path))
        {
            return;
        }
        Assert.False(path.StartsWith(@"\\", StringComparison.Ordinal), path);
        Assert.False(path.StartsWith("//", StringComparison.Ordinal), path);
        if (OperatingSystem.IsWindows())
        {
            Assert.Matches(@"^[A-Za-z]:\\", Path.GetPathRoot(path));
        }
    }

    [Fact(DisplayName = "An address that is not a file is not a local file")]
    public void NotFile() => Assert.False(LocalFile.TryGetPath(new Uri("https://example.com/x.md"), out _));
}
