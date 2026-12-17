using PolhemMd.Documents;

namespace PolhemMd.UnitTests.Documents;

public sealed class ImageSitesTests
{
    [Theory(DisplayName = "A site is read from its host name or from an address, in lower case; other text is no site")]
    [InlineData("img.shields.io", "img.shields.io")]
    [InlineData("  SonarCloud.io ", "sonarcloud.io")]
    [InlineData("https://img.shields.io/badge/x-y-green", "img.shields.io")]
    [InlineData("http://example.com:8080/a.png", "example.com")]
    [InlineData("ftp://example.com", null)]
    [InlineData("not a site", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void TryReadHost(string? text, string? expected)
    {
        Assert.Equal(expected is not null, ImageSites.TryReadHost(text, out var host));
        if (expected is not null)
        {
            Assert.Equal(expected, host);
        }
    }

    [Theory(DisplayName = "An image loads from a trusted host, case ignored, but not from its subdomains, and never over http into an https document")]
    [InlineData("https://img.shields.io/badge.svg", "https://example.com/README.md", true)]
    [InlineData("https://IMG.SHIELDS.IO/badge.svg", "https://example.com/README.md", true)]
    [InlineData("https://cdn.img.shields.io/badge.svg", "https://example.com/README.md", false)]
    [InlineData("https://tracker.test/pixel.gif", "https://example.com/README.md", false)]
    [InlineData("http://img.shields.io/badge.svg", "https://example.com/README.md", false)]
    [InlineData("http://img.shields.io/badge.svg", "http://example.com/README.md", true)]
    public void Allows(string image, string document, bool expected)
    {
        Assert.Equal(expected, ImageSites.Allows(["img.shields.io"], new Uri(image), new Uri(document)));
    }

    [Fact(DisplayName = "Adding sites keeps each once, case ignored, and says whether any was new")]
    public void Add()
    {
        List<string> sites = ["img.shields.io"];
        Assert.True(ImageSites.Add(sites, ["IMG.shields.io", "SonarCloud.io"]));
        Assert.Equal(["img.shields.io", "sonarcloud.io"], sites);
        Assert.False(ImageSites.Add(sites, ["sonarcloud.io"]));
    }
}
