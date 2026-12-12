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
