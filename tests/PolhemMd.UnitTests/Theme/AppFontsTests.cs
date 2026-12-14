using System.Globalization;
using PolhemMd.Settings;
using PolhemMd.Theme;

namespace PolhemMd.UnitTests.Theme;

public sealed class AppFontsTests
{
    [Theory(DisplayName = "The CJK fonts put the language's own first, and keep the others after it")]
    [InlineData("zh-TW", "PingFang TC")]
    [InlineData("zh-Hant-HK", "PingFang TC")]
    [InlineData("zh-Hans-CN", "PingFang SC")]
    [InlineData("zh-CN", "PingFang SC")]
    [InlineData("ja-JP", "Hiragino Sans")]
    [InlineData("en-US", "PingFang TC")]
    public void CjkOrder(string culture, string first)
    {
        var families = AppFonts.CjkFamilies(CultureInfo.GetCultureInfo(culture), android: false);

        Assert.Equal(first, families[0]);
        Assert.Contains("PingFang TC", families);
        Assert.Contains("PingFang SC", families);
        Assert.Contains("Hiragino Sans", families);
        Assert.Equal(families.Count, families.Distinct().Count());
    }

    [Theory(DisplayName = "On Android the CJK fonts are the language's own Noto Sans CJK name alone")]
    [InlineData("zh-TW", "Noto Sans CJK TC")]
    [InlineData("zh-CN", "Noto Sans CJK SC")]
    [InlineData("ja-JP", "Noto Sans CJK JP")]
    [InlineData("en-US", "Noto Sans CJK TC")]
    public void CjkOnAndroid(string culture, string only)
    {
        var families = AppFonts.CjkFamilies(CultureInfo.GetCultureInfo(culture), android: true);

        Assert.Equal([only], families);
    }

    [Theory(DisplayName = "In the browser the CJK fonts are the downloaded Noto Sans subsets, the language's own first, and its file is the one downloaded")]
    [InlineData("zh-TW", "TC")]
    [InlineData("zh-CN", "SC")]
    [InlineData("ja-JP", "JP")]
    [InlineData("en-US", "TC")]
    public void CjkInBrowser(string culture, string code)
    {
        var families = AppFonts.BrowserCjkFamilies(CultureInfo.GetCultureInfo(culture));

        Assert.Equal($"fonts:cjk-{code.ToLowerInvariant()}#Noto Sans {code}", families[0]);
        Assert.Equal(new Uri($"fonts:cjk-{code.ToLowerInvariant()}"), AppFonts.BrowserCjkCollection(CultureInfo.GetCultureInfo(culture)));
        Assert.Equal(["JP", "SC", "TC"], families.Select(f => f[^2..]).Order());
        Assert.Equal($"NotoSans{code}-Regular.otf", AppFonts.BrowserCjkFile(CultureInfo.GetCultureInfo(culture)));
    }

    [Fact(DisplayName = "In the browser the emoji font falls back after every CJK font")]
    public void EmojiInBrowser()
    {
        var fallbacks = AppFonts.BrowserFallbacks(CultureInfo.GetCultureInfo("zh-TW"));

        Assert.Equal(AppFonts.BrowserCjkFamilies(CultureInfo.GetCultureInfo("zh-TW")), fallbacks.Take(3));
        Assert.Equal("fonts:emoji#Noto Color Emoji", fallbacks[^1]);
        Assert.Equal(new Uri("fonts:emoji"), AppFonts.BrowserEmojiCollection);
    }

    [Theory(DisplayName = "The document's font starts with the kind chosen and falls back to the CJK fonts")]
    [InlineData("Sans", "Inter")]
    [InlineData("Serif", "Georgia")]
    [InlineData("Mono", "Menlo")]
    public void DocumentFont(string font, string first)
    {
        var names = AppFonts.Document(Enum.Parse<EditorFont>(font), CultureInfo.GetCultureInfo("zh-TW")).FamilyNames.ToList();

        Assert.Equal(first, names[0]);
        Assert.Contains("PingFang TC", names);
    }
}
