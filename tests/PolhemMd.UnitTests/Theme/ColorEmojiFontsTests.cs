using System.Globalization;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.VisualTree;
using Polhem.Markdown.Avalonia;
using PolhemMd.Settings;
using PolhemMd.Theme;

namespace PolhemMd.UnitTests.Theme;

public sealed class ColorEmojiFontsTests
{
    [AvaloniaFact(DisplayName = "An emoji in a heading or in bold text is drawn in the emoji font's own weight, which a PDF can draw")]
    public void BoldEmojiNotMadeBold()
    {
        var installed = SkiaSharp.SKFontManager.Default.GetFontFamilies();
        Assert.SkipUnless(ColorEmojiFonts.Families.Any(installed.Contains), "No colour emoji font is installed.");
        var culture = CultureInfo.GetCultureInfo("zh-TW");
        var viewer = new MarkdownViewer { CjkFontFamily = AppFonts.Cjk(culture), Width = 600 };
        TextElement.SetFontFamily(viewer, AppFonts.Document(EditorFont.Sans, culture));
        var window = new Window { Content = viewer, Width = 800, Height = 600 };
        window.Show();
        viewer.Markdown = "# 📌 結語\n\n**Bold 🚀 text.**\n";
        window.UpdateLayout();

        var emoji = viewer.GetVisualDescendants().OfType<TextBlock>()
            .SelectMany(text => text.TextLayout.TextLines.SelectMany(line => line.TextRuns).OfType<ShapedTextRun>())
            .Where(run => ColorEmojiFonts.Families.Contains(run.GlyphRun.GlyphTypeface.FamilyName))
            .ToList();

        Assert.Equal(2, emoji.Count);
        Assert.All(emoji, run => Assert.Equal(FontSimulations.None, run.GlyphRun.GlyphTypeface.FontSimulations));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The collection gives only the colour emoji families, by name, and lists none of its own")]
    public void OnlyEmojiFamilies()
    {
        using var fonts = new ColorEmojiFonts();

        Assert.Equal(new Uri("fonts:emoji"), fonts.Key);
        Assert.Empty(fonts);
        var count = fonts.Count;
        Assert.Equal(0, count);
        Assert.Throws<ArgumentOutOfRangeException>(() => fonts[0]);
        Assert.Equal(ColorEmojiFonts.Families.Length, ColorEmojiFonts.Fallbacks.Count());
        Assert.All(ColorEmojiFonts.Fallbacks, f => Assert.StartsWith("fonts:emoji#", f.FontFamily.ToString(), StringComparison.Ordinal));
        Assert.False(fonts.TryGetNearestMatch("Inter", FontStyle.Normal, FontWeight.Bold, FontStretch.Normal, out _));
        Assert.False(fonts.TryMatchCharacter('中', FontStyle.Normal, FontWeight.Bold, FontStretch.Normal, null, null, out _));
        Assert.False(fonts.TryMatchCharacter(0x1F600, FontStyle.Normal, FontWeight.Bold, FontStretch.Normal, "Inter", null, out _));
        Assert.False(fonts.TryGetFamilyTypefaces("Apple Color Emoji", out _));
    }

    [AvaloniaFact(DisplayName = "An emoji is matched to an installed colour emoji font in its own weight, and nothing is made bold")]
    public void MatchesInOwnWeight()
    {
        var installed = SkiaSharp.SKFontManager.Default.GetFontFamilies();
        Assert.SkipUnless(ColorEmojiFonts.Families.Any(installed.Contains), "No colour emoji font is installed.");
        using var fonts = new ColorEmojiFonts();

        Assert.True(fonts.TryMatchCharacter(0x1F600, FontStyle.Normal, FontWeight.Bold, FontStretch.Normal, null, null, out var typeface));
        Assert.StartsWith("fonts:emoji#", typeface.FontFamily.ToString(), StringComparison.Ordinal);
        var name = ColorEmojiFonts.Families.First(installed.Contains);
        Assert.True(fonts.TryGetNearestMatch(name, FontStyle.Normal, FontWeight.Bold, FontStretch.Normal, out var glyphTypeface));
        Assert.Equal(FontSimulations.None, glyphTypeface.FontSimulations);
        Assert.False(fonts.TryCreateSyntheticGlyphTypeface(glyphTypeface, FontStyle.Normal, FontWeight.Bold, FontStretch.Normal, out _));
    }
}
