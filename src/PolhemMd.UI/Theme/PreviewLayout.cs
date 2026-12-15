using System.Globalization;
using System.Text;
using Polhem.Markdown.Avalonia;

namespace PolhemMd.Theme;

/// <summary>
/// How the preview lays a document out, the way readers know from GitHub: a font size of space between blocks, headings
/// at GitHub's sizes, and a rule under the first two heading levels. Every value is a multiple of the font size, so the
/// layout holds at any size the user chooses. An exported HTML page takes the same layout from <see cref="Css"/>.
/// </summary>
internal static class PreviewLayout
{
    /// <summary>The space between top-level blocks, in multiples of the document's font size.</summary>
    public const double BlockSpacing = 1;

    /// <summary>The space between a ruled heading's text and its rule, in multiples of the heading's font size.</summary>
    /// <remarks>The viewer keeps the same gap of its own; the exported page needs it written out.</remarks>
    public const double HeadingRuleGap = 0.3;

    /// <summary>The size of each heading level, from 1 to 6, in multiples of the document's font size.</summary>
    public static IReadOnlyList<double> HeadingScale { get; } = [2, 1.5, 1.25, 1, 0.875, 0.85];

    /// <summary>Lays the viewer's text out with the preview's layout.</summary>
    public static void Apply(MarkdownViewer viewer)
    {
        viewer.BlockSpacing = BlockSpacing;
        viewer.HeadingScale = HeadingScale;
        viewer.ShowHeadingRules = true;
    }

    /// <summary>The CSS that lays an exported page's text out as the preview does.</summary>
    /// <param name="fontSize">The size of the document's text, in pixels.</param>
    public static string Css(double fontSize)
    {
        var css = new StringBuilder();
        // The viewer spaces its top-level blocks by the document's font size, whatever their own size; a heading's em
        // would be its own, larger size, so the space is written in pixels. The `:is` list carries a class, so the rule
        // outweighs the package's own spacing around alerts and footnotes, which names two classes.
        css.Append("body > .pmd > * + :is(*, .pmd-alert, .pmd-footnotes) { margin-top: ").Append(Number(BlockSpacing * fontSize)).Append("px; }\n");
        for (var level = 1; level <= HeadingScale.Count; level++)
        {
            css.Append("body > .pmd h").Append(level).Append(" { font-size: ").Append(Number(HeadingScale[level - 1])).Append("em; }\n");
        }
        css.Append("body > .pmd .pmd-front-matter-title { font-size: ").Append(Number(HeadingScale[0])).Append("em; }\n");
        css.Append("body > .pmd :is(h1, h2) { padding-bottom: ").Append(Number(HeadingRuleGap))
            .Append("em; border-bottom: 1px solid var(--pmd-rule, rgba(128, 128, 128, 0.35)); }\n");
        return css.ToString();
    }

    private static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
