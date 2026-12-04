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
}
