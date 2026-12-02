using PolhemMd.GitHub;

namespace PolhemMd.UnitTests.GitHub;

public sealed class GitHubFileTests
{
    [Theory(DisplayName = "A GitHub file page and a raw file address name the same file")]
    [InlineData("https://github.com/octo/notes/blob/main/docs/guide.md")]
    [InlineData("https://www.github.com/octo/notes/blob/main/docs/guide.md")]
    [InlineData("https://raw.githubusercontent.com/octo/notes/main/docs/guide.md")]
    [InlineData("https://raw.githubusercontent.com/octo/notes/refs/heads/main/docs/guide.md")]
    public void ParsesAddresses(string address)
    {
        Assert.True(GitHubFile.TryParse(new Uri(address), out var file));

        Assert.Equal(new GitHubFile("octo", "notes", "main", "docs/guide.md"), file);
        Assert.Equal("octo/notes", file.FullName);
        Assert.Equal("guide.md", file.Name);
    }

    [Theory(DisplayName = "Addresses other than a GitHub file are not GitHub files")]
    [InlineData("https://github.com/octo/notes")]
    [InlineData("https://github.com/octo/notes/tree/main/docs")]
    [InlineData("http://raw.githubusercontent.com/octo/notes/main/a.md")]
    [InlineData("https://gitlab.com/octo/notes/-/blob/main/a.md")]
    [InlineData("https://raw.githubusercontent.com/octo/notes/main")]
    public void RejectsOtherAddresses(string address) => Assert.False(GitHubFile.TryParse(new Uri(address), out _));

    [Fact(DisplayName = "A file's names with spaces are unescaped when read and escaped again in its addresses")]
    public void EscapesNames()
    {
        Assert.True(GitHubFile.TryParse(new Uri("https://github.com/octo/notes/blob/main/my%20notes/read%20me.md"), out var file));

        Assert.Equal("my notes/read me.md", file.Path);
        Assert.Equal("https://raw.githubusercontent.com/octo/notes/main/my%20notes/read%20me.md", file.RawAddress.AbsoluteUri);
        Assert.Equal("https://github.com/octo/notes/blob/main/my%20notes/read%20me.md", file.WebAddress.AbsoluteUri);
    }

    [Fact(DisplayName = "The same file in a fork keeps its path")]
    public void OnFork()
    {
        var file = new GitHubFile("octo", "notes", "main", "a.md").On("me", "notes-fork", "update");

        Assert.Equal(new GitHubFile("me", "notes-fork", "update", "a.md"), file);
    }
}
