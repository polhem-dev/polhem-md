using System.Globalization;
using Polhem.Markdown;
using PolhemMd.Export;
using PolhemMd.Settings;

namespace PolhemMd.UnitTests.Export;

public sealed class ExportStyleTests
{
    private static readonly CultureInfo s_english = CultureInfo.GetCultureInfo("en-US");

    [Theory(DisplayName = "The page's text is in the document's kind of font, then the CJK fonts, then the kind's generic family")]
    [InlineData("Sans", "\"Inter\"", "sans-serif")]
    [InlineData("Serif", "\"Georgia\"", "serif")]
    [InlineData("Mono", "\"Menlo\"", "monospace")]
    public void Font(string font, string first, string generic)
    {
        var css = ExportStyle.StyleSheet(Enum.Parse<EditorFont>(font), 15, ReadingWidth.Standard, ThemePreference.System, s_english);

        var family = css.Split('\n').Single(l => l.StartsWith("body {", StringComparison.Ordinal));
        Assert.StartsWith("body { font-family: " + first + ",", family, StringComparison.Ordinal);
        Assert.Contains("\"PingFang TC\"", family, StringComparison.Ordinal);
        Assert.Contains(", " + generic + ";", family, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "The font size and the column are the preview's, in pixels written the same in every culture")]
    public void SizeAndColumn()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            // A culture that writes a decimal comma must not reach the CSS.
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            var css = ExportStyle.StyleSheet(EditorFont.Sans, 15.5, ReadingWidth.Standard, ThemePreference.System, s_english);

            Assert.Contains("font-size: 15.5px;", css, StringComparison.Ordinal);
            Assert.Contains("@media screen { body > .pmd { max-width: 775px; padding: 20px 32px 40px; } }", css, StringComparison.Ordinal);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Theory(DisplayName = "The page's column on screen follows the reading width in the font size, and Full leaves it as wide as the window")]
    [InlineData("Standard", "1000px")]
    [InlineData("Wide", "1260px")]
    [InlineData("Full", "none")]
    public void Column(string width, string maxWidth)
    {
        var css = ExportStyle.StyleSheet(EditorFont.Sans, 20, Enum.Parse<ReadingWidth>(width), ThemePreference.System, s_english);

        Assert.Contains("@media screen { body > .pmd { max-width: " + maxWidth + "; padding: 20px 32px 40px; } }", css, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "The page takes the preview's layout: a font size between blocks, GitHub's heading sizes and a rule under the first two levels, written the same in every culture")]
    public void Layout()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            var css = ExportStyle.StyleSheet(EditorFont.Sans, 16, ReadingWidth.Standard, ThemePreference.System, s_english);

            Assert.Contains("body > .pmd > * + :is(*, .pmd-alert, .pmd-footnotes) { margin-top: 16px; }", css, StringComparison.Ordinal);
            Assert.Contains("body > .pmd h1 { font-size: 2em; }", css, StringComparison.Ordinal);
            Assert.Contains("body > .pmd h2 { font-size: 1.5em; }", css, StringComparison.Ordinal);
            Assert.Contains("body > .pmd h3 { font-size: 1.25em; }", css, StringComparison.Ordinal);
            Assert.Contains("body > .pmd h4 { font-size: 1em; }", css, StringComparison.Ordinal);
            Assert.Contains("body > .pmd h5 { font-size: 0.875em; }", css, StringComparison.Ordinal);
            Assert.Contains("body > .pmd h6 { font-size: 0.85em; }", css, StringComparison.Ordinal);
            Assert.Contains("body > .pmd .pmd-front-matter-title { font-size: 2em; }", css, StringComparison.Ordinal);
            Assert.Contains("body > .pmd :is(h1, h2) { padding-bottom: 0.3em; border-bottom: 1px solid", css, StringComparison.Ordinal);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Theory(DisplayName = "A fixed theme fixes the page's colors on screen only, and following the system leaves them to the browser")]
    [InlineData("System", null)]
    [InlineData("Light", "@media screen { html { color-scheme: light; } }")]
    [InlineData("Dark", "@media screen { html { color-scheme: dark; } }")]
    public void Theme(string theme, string? rule)
    {
        var css = ExportStyle.StyleSheet(EditorFont.Sans, 15, ReadingWidth.Standard, Enum.Parse<ThemePreference>(theme), s_english);

        if (rule is null)
        {
            Assert.DoesNotContain("color-scheme", css, StringComparison.Ordinal);
        }
        else
        {
            Assert.Contains(rule, css, StringComparison.Ordinal);
            // Every color-scheme rule is inside the screen's, so a printed page keeps the package's light colors.
            Assert.Equal(1, css.Split("color-scheme").Length - 1);
        }
    }

    [Theory(DisplayName = "The CSS for any setting is accepted by the page writer, which refuses a style that ends its element")]
    [InlineData("Sans", "System", "en-US")]
    [InlineData("Serif", "Dark", "zh-TW")]
    [InlineData("Mono", "Light", "ja-JP")]
    public void AcceptedByThePage(string font, string theme, string culture)
    {
        var css = ExportStyle.StyleSheet(Enum.Parse<EditorFont>(font), 17, ReadingWidth.Standard, Enum.Parse<ThemePreference>(theme), CultureInfo.GetCultureInfo(culture));

        Assert.DoesNotContain("</style", css, StringComparison.OrdinalIgnoreCase);
        var page = MarkdownHtml.ToPage("# Title", htmlOptions: new MarkdownHtmlOptions { StyleSheet = css });
        Assert.Contains(css, page, StringComparison.Ordinal);
    }
}
