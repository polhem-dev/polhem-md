using System.Text.Json;
using PolhemMd.GitHub;

namespace PolhemMd.UnitTests.GitHub;

public sealed class GitHubTokenTests
{
    private static readonly DateTimeOffset s_now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact(DisplayName = "A token response's lifetimes become the times its tokens run out")]
    public void FromResponse()
    {
        using var json = JsonDocument.Parse("""{"access_token":"a","expires_in":28800,"refresh_token":"r","refresh_token_expires_in":15724800}""");

        var token = GitHubToken.FromResponse(json.RootElement, s_now);

        Assert.Equal("a", token.AccessToken);
        Assert.Equal(s_now.AddHours(8), token.ExpiresAt);
        Assert.Equal("r", token.RefreshToken);
        Assert.Equal(s_now.AddSeconds(15724800), token.RefreshExpiresAt);
    }

    [Fact(DisplayName = "A token response without an access token means signing in again")]
    public void FromResponseWithoutToken()
    {
        using var json = JsonDocument.Parse("""{"error":"bad"}""");

        var ex = Assert.Throws<GitHubException>(() => GitHubToken.FromResponse(json.RootElement, s_now));
        Assert.Equal(GitHubFailure.SignInNeeded, ex.Failure);
    }

    [Fact(DisplayName = "A token is refreshed within five minutes of its end, while the refresh token lasts")]
    public void Expiry()
    {
        var token = new GitHubToken("a", s_now.AddHours(1), "r", s_now.AddDays(1));

        Assert.False(token.NeedsRefresh(s_now));
        Assert.False(token.NeedsRefresh(s_now.AddMinutes(54)));
        Assert.True(token.NeedsRefresh(s_now.AddMinutes(56)));
        Assert.True(token.CanRefresh(s_now.AddHours(2)));
        Assert.False(token.CanRefresh(s_now.AddDays(2)));
        Assert.False(new GitHubToken("a", null, null, null).NeedsRefresh(s_now.AddYears(1)));
    }

    [Fact(DisplayName = "A token kept as text reads back the same, and text that is not one reads as none")]
    public void RoundTrip()
    {
        var token = new GitHubToken("a", s_now.AddHours(8), "r", s_now.AddDays(180));

        Assert.Equal(token, GitHubToken.Deserialize(token.Serialize()));
        Assert.Null(GitHubToken.Deserialize(null));
        Assert.Null(GitHubToken.Deserialize("not json"));
        Assert.Null(GitHubToken.Deserialize("""{"AccessToken":""}"""));
    }
}
