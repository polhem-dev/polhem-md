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

    [Fact(DisplayName = "A link that hides a share's slashes, resolved against a folder, is not a local file")]
    public void EscapedSlashes()
    {
        var folder = PolhemMd.Views.DocumentWindow.FolderAddress(Path.GetTempPath());

        Assert.False(LocalFile.TryGetPath(new Uri(folder, "/%2Fevil.example/share/x.md"), out _));
        Assert.False(LocalFile.TryGetPath(new Uri(folder, "/%5Cevil.example/share/x.md"), out _));
    }

    [Fact(DisplayName = "An address that is not a file is not a local file")]
    public void NotFile() => Assert.False(LocalFile.TryGetPath(new Uri("https://example.com/x.md"), out _));
}
