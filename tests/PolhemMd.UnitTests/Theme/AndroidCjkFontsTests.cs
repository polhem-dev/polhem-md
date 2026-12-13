using PolhemMd.Theme;

namespace PolhemMd.UnitTests.Theme;

public sealed class AndroidCjkFontsTests
{
    [Theory(DisplayName = "Each Noto Sans CJK name is asked for under the language tag Android lists it under")]
    [InlineData("Noto Sans CJK TC", "zh-Hant")]
    [InlineData("Noto Sans CJK SC", "zh-Hans")]
    [InlineData("Noto Sans CJK JP", "ja")]
    public void LanguageTag(string notoName, string tag)
    {
        Assert.Equal(tag, AndroidCjkFonts.LanguageTag(notoName));
    }
}
