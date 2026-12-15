using System.Globalization;
using System.Text;
using PolhemMd.Settings;
using PolhemMd.Theme;

namespace PolhemMd.Export;

/// <summary>
/// The CSS an exported page adds after the package's own, so the page reads as the preview does: the document's font
/// and size, the preview's column of text and layout, and the app's light or dark theme.
/// </summary>
internal static class ExportStyle
{
    /// <summary>
    /// The interface font the preview uses for sans-serif text, then the fonts a browser has in its place when Inter
    /// is not installed.
    /// </summary>
    private static readonly string[] s_sans = ["Inter", "system-ui", "-apple-system", "Segoe UI", "Roboto", "Noto Sans", "Helvetica Neue", "Arial"];

    // CSS keywords, which a font list names without quotes.
    private static readonly HashSet<string> s_keywords = new(StringComparer.Ordinal) { "system-ui", "-apple-system", "sans-serif", "serif", "monospace" };

    /// <summary>The CSS for the given settings, to pass as the page's extra style sheet.</summary>
    /// <param name="font">The kind of font the document is in.</param>
    /// <param name="fontSize">The size of the document's text, in pixels.</param>
    /// <param name="readingWidth">How wide the column of text grows, as in the preview.</param>
    /// <param name="theme">The app's theme: following the system keeps the page following the reader's browser.</param>
    /// <param name="culture">The interface language, which decides the order of the CJK fonts, as in the preview.</param>
    public static string StyleSheet(EditorFont font, double fontSize, ReadingWidth readingWidth, ThemePreference theme, CultureInfo culture)
    {
        var css = new StringBuilder();
        // NOTE: the package's page sets `color-scheme: light dark`, and light for print. A fixed theme applies to the
        // screen only, so a printed page stays light.
        if (theme != ThemePreference.System)
        {
            css.Append("@media screen { html { color-scheme: ").Append(theme == ThemePreference.Dark ? "dark" : "light").Append("; } }\n");
        }
        css.Append("body { font-family: ").Append(FontList(DocumentFamilies(font, culture))).Append("; font-size: ")
            .Append(Pixels(fontSize)).Append("; }\n");
        css.Append(".pmd { --pmd-code-font: ").Append(FontList([.. Split(AppFonts.Mono), "monospace"])).Append("; }\n");
        // The package's page has a column of its own, and no column at all when printed; on screen it takes the preview's.
        var textWidth = PreviewColumn.TextMaxWidth(readingWidth, fontSize);
        css.Append("@media screen { body > .pmd { max-width: ").Append(double.IsPositiveInfinity(textWidth) ? "none" : Pixels(textWidth))
            .Append("; padding: ").Append(Pixels(PreviewColumn.TopPadding)).Append(' ').Append(Pixels(PreviewColumn.SidePadding))
            .Append(' ').Append(Pixels(PreviewColumn.BottomPadding)).Append("; } }\n");
        css.Append(PreviewLayout.Css(fontSize));
        return css.ToString();
    }

    /// <summary>The fonts of the document's text: the chosen kind, the CJK fonts, then the kind's generic family.</summary>
    private static IEnumerable<string> DocumentFamilies(EditorFont font, CultureInfo culture)
    {
        var (main, generic) = font switch
        {
            EditorFont.Serif => (Split(AppFonts.Serif), "serif"),
            EditorFont.Mono => (Split(AppFonts.Mono), "monospace"),
            _ => (s_sans, "sans-serif"),
        };
        // The browser's own list names the fonts the page downloaded into the app, which the reader of the file has not.
        var cjk = OperatingSystem.IsBrowser() ? AppFonts.CjkFamilies(culture, android: false) : AppFonts.CjkFamilies(culture);
        return [.. main, .. cjk, generic];
    }

    private static string[] Split(string families) =>
        families.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static string FontList(IEnumerable<string> families) =>
        string.Join(", ", families.Select(f => s_keywords.Contains(f) ? f : Quote(f)));

    // The names are the app's own, but a quote or a backslash in one would still end the string early, so both are
    // escaped. `ExportStyleTests` checks that the CSS holds no `</style`, which `MarkdownHtml.ToPage` refuses.
    private static string Quote(string family) =>
        "\"" + family.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";

    private static string Pixels(double value) => value.ToString("0.##", CultureInfo.InvariantCulture) + "px";
}
