using System.Globalization;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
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
        var families = AppFonts.CjkFamilies(CultureInfo.GetCultureInfo(culture));

        Assert.Equal(first, families[0]);
        Assert.Contains("PingFang TC", families);
        Assert.Contains("PingFang SC", families);
        Assert.Contains("Hiragino Sans", families);
        Assert.Equal(families.Count, families.Distinct().Count());
    }

    [Theory(DisplayName = "The document's font starts with the kind chosen and falls back to the CJK fonts")]
    [InlineData("Sans", "Geist")]
    [InlineData("Serif", "Georgia")]
    [InlineData("Mono", "Geist Mono")]
    public void DocumentFont(string font, string first)
    {
        var names = AppFonts.Document(Enum.Parse<EditorFont>(font), CultureInfo.GetCultureInfo("zh-TW")).FamilyNames.ToList();

        Assert.Equal(first, names[0]);
        Assert.Contains("PingFang TC", names);
    }

    [AvaloniaFact(DisplayName = "The app's own fonts load: Geist and Geist Mono, with bold")]
    public void GeistLoads()
    {
        foreach (var (family, weight) in new[] { (AppFonts.Interface, FontWeight.Normal), (AppFonts.Interface, FontWeight.Bold), ("fonts:Geist#Geist Mono", FontWeight.Normal) })
        {
            Assert.True(
                FontManager.Current.TryGetGlyphTypeface(new Typeface(new FontFamily(family), weight: weight), out var glyphs),
                $"{family} {weight}");
            Assert.StartsWith("Geist", glyphs.FamilyName, StringComparison.Ordinal);
        }
    }
}
