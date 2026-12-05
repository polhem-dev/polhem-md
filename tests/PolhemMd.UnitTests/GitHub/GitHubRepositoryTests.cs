using PolhemMd.GitHub;

namespace PolhemMd.UnitTests.GitHub;

public sealed class GitHubRepositoryTests
{
    [Theory(DisplayName = "The address of a repository's page is read as the repository")]
    [InlineData("https://github.com/o/r", "o/r")]
    [InlineData("https://www.github.com/o/r/", "o/r")]
    [InlineData("https://github.com/o/r.git", "o/r")]
    public void ReadsRepository(string address, string fullName)
    {
        Assert.True(GitHubRepository.TryParse(new Uri(address), out var repository));
        Assert.Equal(fullName, repository.FullName);
    }

    [Theory(DisplayName = "Any other address, a page inside a repository's included, is not a repository")]
    [InlineData("https://github.com/o")]
    [InlineData("https://github.com/o/r/blob/main/README.md")]
    [InlineData("https://example.test/o/r")]
    [InlineData("http://github.com/o/r")]
    public void OtherAddresses(string address) => Assert.False(GitHubRepository.TryParse(new Uri(address), out _));
}
