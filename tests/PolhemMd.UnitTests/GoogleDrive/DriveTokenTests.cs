using PolhemMd.GoogleDrive;

namespace PolhemMd.UnitTests.GoogleDrive;

public sealed class DriveTokenTests
{
    private static readonly DateTimeOffset s_now = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact(DisplayName = "A consent's tokens run out when Google says, the refresh token too while the consent screen is in testing")]
    public void FromConsent()
    {
        var response = FakeDriveSignIn.Response("a", "r", 3599, """{"access_token":"a","refresh_token":"r","expires_in":3599,"refresh_token_expires_in":604799}""");

        var token = DriveToken.FromResponse(response, s_now);

        Assert.Equal(new DriveToken("a", s_now.AddSeconds(3599), "r", s_now.AddSeconds(604799), null), token);
        Assert.True(token.CanRefresh(s_now.AddDays(6)));
        Assert.False(token.CanRefresh(s_now.AddDays(7)));
    }

    [Fact(DisplayName = "A refresh keeps the refresh token, its end and the account, which its response does not carry")]
    public void FromRefresh()
    {
        var earlier = new DriveToken("a", s_now, "r", s_now.AddDays(7), "octo@example.com");

        var token = DriveToken.FromResponse(FakeDriveSignIn.Response("b", refreshToken: null), s_now.AddHours(1), earlier);

        Assert.Equal(new DriveToken("b", s_now.AddHours(2), "r", s_now.AddDays(7), "octo@example.com"), token);
    }

    [Fact(DisplayName = "A token is refreshed shortly before it runs out, and one that ran out keeps only the account")]
    public void Lifetimes()
    {
        var token = new DriveToken("a", s_now.AddMinutes(10), "r", null, "octo@example.com");

        Assert.False(token.NeedsRefresh(s_now));
        Assert.True(token.NeedsRefresh(s_now.AddMinutes(6)));
        Assert.True(token.CanRefresh(s_now.AddYears(1)));
        Assert.Equal(new DriveToken(string.Empty, null, null, null, "octo@example.com"), token.RanOut());
        Assert.True(token.RanOut().NeedsReconnect);
    }

    [Fact(DisplayName = "Kept tokens read back as they were, and text that is not such tokens reads as no connection")]
    public void Serializes()
    {
        var token = new DriveToken("a", s_now, "r", s_now.AddDays(7), "octo@example.com");

        Assert.Equal(token, DriveToken.Deserialize(token.Serialize()));
        Assert.Null(DriveToken.Deserialize(null));
        Assert.Null(DriveToken.Deserialize("not json"));
        Assert.Null(DriveToken.Deserialize("{}"));
    }
}
