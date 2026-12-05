using System.Net;
using System.Text;
using PolhemMd.GitHub;
using PolhemMd.Updates;

namespace PolhemMd.UnitTests.Updates;

public sealed class ReleaseFeedTests
{
    private static readonly string s_latest = ReleaseFeed.Latest.ToString();

    [Fact(DisplayName = "The latest release gives its version, its page and its notes")]
    public async Task ReadsLatest()
    {
        var http = new FakeHttpHandler().Text(s_latest, Release("v0.4.0", "https://github.com/polhem-dev/polhem-md/releases/tag/v0.4.0", "- New things"), "application/json");

        var release = await ReleaseFeed.ReadLatestAsync(http.Client(), TestContext.Current.CancellationToken);

        Assert.NotNull(release);
        Assert.Equal(new Version(0, 4, 0), release.Version);
        Assert.Equal(new Uri("https://github.com/polhem-dev/polhem-md/releases/tag/v0.4.0"), release.Page);
        Assert.Equal("- New things", release.Notes);
    }

    [Theory(DisplayName = "A page outside the repository's releases is never opened: the list of releases is, instead")]
    [InlineData("https://example.test/polhem-dev/polhem-md/releases/tag/v0.4.0")]
    [InlineData("http://github.com/polhem-dev/polhem-md/releases/tag/v0.4.0")]
    [InlineData("https://github.com:8443/polhem-dev/polhem-md/releases/tag/v0.4.0")]
    [InlineData("https://github.com/someone/else/releases/tag/v0.4.0")]
    [InlineData("https://github.com/polhem-dev/polhem-md/releasesX/tag")]
    [InlineData("javascript:alert(1)")]
    [InlineData("")]
    public async Task UntrustedPage(string page)
    {
        var http = new FakeHttpHandler().Text(s_latest, Release("v0.4.0", page, ""), "application/json");

        var release = await ReleaseFeed.ReadLatestAsync(http.Client(), TestContext.Current.CancellationToken);

        Assert.Equal(ReleaseFeed.ReleasesPage, release!.Page);
    }

    [Fact(DisplayName = "No release yet, or a tag that names no version, is no release")]
    public async Task NoRelease()
    {
        var none = new FakeHttpHandler();
        var odd = new FakeHttpHandler().Text(s_latest, Release("nightly", "", ""), "application/json");

        Assert.Null(await ReleaseFeed.ReadLatestAsync(none.Client(), TestContext.Current.CancellationToken));
        Assert.Null(await ReleaseFeed.ReadLatestAsync(odd.Client(), TestContext.Current.CancellationToken));
    }

    [Fact(DisplayName = "A refusal, such as GitHub's rate limit, fails with GitHub's message")]
    public async Task Refused()
    {
        var http = new FakeHttpHandler().Answer(s_latest, () => new HttpResponseMessage(HttpStatusCode.Forbidden)
        {
            Content = new StringContent("""{"message":"API rate limit exceeded"}""", Encoding.UTF8, "application/json"),
        });

        var ex = await Assert.ThrowsAsync<GitHubException>(() => ReleaseFeed.ReadLatestAsync(http.Client(), TestContext.Current.CancellationToken));
        Assert.Equal("API rate limit exceeded", ex.Message);
    }

    internal static string Release(string tag, string page, string notes) =>
        System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, string> { ["tag_name"] = tag, ["html_url"] = page, ["body"] = notes });
}
