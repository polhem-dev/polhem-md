using PolhemMd.Documents;

namespace PolhemMd.UnitTests.Documents;

public sealed class RemoteAddressTests
{
    [Theory(DisplayName = "Only http and https addresses are read from what is typed or dropped")]
    [InlineData("https://example.com/a.md", true)]
    [InlineData("  http://example.com/a.md  ", true)]
    [InlineData("ftp://example.com/a.md", false)]
    [InlineData("file:///tmp/a.md", false)]
    [InlineData("example.com/a.md", false)]
    [InlineData("", false)]
    public void TryParse(string text, bool expected)
    {
        Assert.Equal(expected, RemoteAddress.TryParse(text, out _));
    }

    [Theory(DisplayName = "A file page on GitHub or GitLab, or a gist, opens the file itself; other addresses stay as they are")]
    [InlineData("https://github.com/polhem-dev/polhem-md/blob/main/README.md", "https://raw.githubusercontent.com/polhem-dev/polhem-md/main/README.md")]
    [InlineData("https://github.com/o/r/blob/v1.0/docs/en/guide.md", "https://raw.githubusercontent.com/o/r/v1.0/docs/en/guide.md")]
    [InlineData("https://gitlab.com/group/project/-/blob/main/README.md", "https://gitlab.com/group/project/-/raw/main/README.md")]
    [InlineData("https://gist.github.com/someone/0123abcd", "https://gist.githubusercontent.com/someone/0123abcd/raw")]
    [InlineData("https://raw.githubusercontent.com/o/r/main/README.md", "https://raw.githubusercontent.com/o/r/main/README.md")]
    [InlineData("https://example.com/notes.md", "https://example.com/notes.md")]
    public void ToFile(string address, string expected)
    {
        Assert.Equal(new Uri(expected), RemoteAddress.ToFile(new Uri(address)));
    }

    [Theory(DisplayName = "A raw GitHub, GitLab or gist file is shown on its page, and the page reads back the same file; other addresses stay")]
    [InlineData("https://raw.githubusercontent.com/o/r/main/docs/a.md", "https://github.com/o/r/blob/main/docs/a.md")]
    [InlineData("https://gitlab.com/g/sub/p/-/raw/main/README.md", "https://gitlab.com/g/sub/p/-/blob/main/README.md")]
    [InlineData("https://gist.githubusercontent.com/o/abc123/raw", "https://gist.github.com/o/abc123")]
    [InlineData("https://gist.githubusercontent.com/o/abc123/raw/sha/notes.md", "https://gist.github.com/o/abc123")]
    [InlineData("https://example.com/docs/a.md", "https://example.com/docs/a.md")]
    [InlineData("https://raw.githubusercontent.com/o/r", "https://raw.githubusercontent.com/o/r")]
    public void ToPage(string file, string expected)
    {
        var page = RemoteAddress.ToPage(new Uri(file));

        Assert.Equal(new Uri(expected), page);
        if (page.Host != "gist.github.com")
        {
            Assert.Equal(new Uri(file), RemoteAddress.ToFile(page));
        }
    }

    [Theory(DisplayName = "An image is from the document's own site on the same host and scheme, or on another host of the same code host")]
    [InlineData("https://example.com/img/a.png", "https://example.com/docs/a.md", true)]
    [InlineData("https://cdn.example.com/a.png", "https://example.com/a.md", false)]
    [InlineData("https://tracker.test/pixel.gif", "https://example.com/a.md", false)]
    [InlineData("http://example.com/a.png", "https://example.com/a.md", false)]
    [InlineData("https://user-images.githubusercontent.com/1/a.png", "https://raw.githubusercontent.com/o/r/main/README.md", true)]
    [InlineData("https://camo.githubusercontent.com/abc", "https://raw.githubusercontent.com/o/r/main/README.md", true)]
    [InlineData("http://raw.githubusercontent.com/a.png", "https://raw.githubusercontent.com/o/r/main/README.md", false)]
    public void SameOrigin(string image, string document, bool expected)
    {
        Assert.Equal(expected, RemoteAddress.IsSameOrigin(new Uri(image), new Uri(document)));
    }

    [Fact(DisplayName = "A web document is named by its file, or by its host for a bare address, and its Markdown links are known")]
    public void NamesAndLinks()
    {
        Assert.Equal("README.md", RemoteAddress.DisplayName(new Uri("https://example.com/docs/README.md")));
        Assert.Equal("my notes.md", RemoteAddress.DisplayName(new Uri("https://example.com/my%20notes.md")));
        Assert.Equal("example.com", RemoteAddress.DisplayName(new Uri("https://example.com/")));
        Assert.True(RemoteAddress.IsMarkdown(new Uri("https://example.com/guide.md")));
        Assert.False(RemoteAddress.IsMarkdown(new Uri("https://example.com/guide.html")));
        Assert.False(RemoteAddress.IsMarkdown(new Uri("file:///tmp/guide.md")));
    }
}
