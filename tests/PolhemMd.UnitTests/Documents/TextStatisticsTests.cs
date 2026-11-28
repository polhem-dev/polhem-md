using PolhemMd.Documents;

namespace PolhemMd.UnitTests.Documents;

public sealed class TextStatisticsTests
{
    [Theory(DisplayName = "Words are counted by runs of letters, and each CJK character as one")]
    [InlineData("", 0)]
    [InlineData("Hello, world!", 2)]
    [InlineData("# A heading\n\n- don't stop", 4)]
    [InlineData("中文字", 3)]
    [InlineData("Polhem 編輯器 v2", 5)]
    public void CountWords(string text, int expected) => Assert.Equal(expected, TextStatistics.CountWords(text));
}
