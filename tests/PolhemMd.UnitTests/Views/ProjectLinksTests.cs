using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class ProjectLinksTests
{
    [Theory(DisplayName = "The privacy policy opens on the download site in the interface's language, and in English otherwise")]
    [InlineData("en", "https://md.polhem.dev/privacy.html")]
    [InlineData("zh-Hant", "https://md.polhem.dev/zh-TW/privacy.html")]
    [InlineData("zh-Hans", "https://md.polhem.dev/zh-CN/privacy.html")]
    [InlineData("ja", "https://md.polhem.dev/ja/privacy.html")]
    [InlineData("fr", "https://md.polhem.dev/privacy.html")]
    public void PrivacyPolicy(string language, string expected) =>
        Assert.Equal(new Uri(expected), ProjectLinks.PrivacyPolicy(language));

    [Fact(DisplayName = "Each privacy policy page the app links to is on the download site")]
    public void PrivacyPolicyPagesExist()
    {
        var site = Path.Combine(RepositoryRoot(), "site");
        foreach (var language in new[] { "en", "zh-Hant", "zh-Hans", "ja" })
        {
            var path = ProjectLinks.PrivacyPolicy(language).AbsolutePath[ProjectLinks.Site.AbsolutePath.Length..];
            Assert.True(File.Exists(Path.Combine(site, path)), path);
        }
    }

    private static string RepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "PolhemMd.slnx")))
            {
                return folder.FullName;
            }
        }
        throw new InvalidOperationException("The repository root was not found.");
    }
}
