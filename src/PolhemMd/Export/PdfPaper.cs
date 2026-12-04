using System.Globalization;
using Polhem.Markdown.Avalonia;

namespace PolhemMd.Export;

/// <summary>The paper an exported PDF is laid out on.</summary>
internal static class PdfPaper
{
    /// <summary>Letter in the United States and Canada, where it is the usual paper, and A4 elsewhere.</summary>
    public static MarkdownPdfPaper For(RegionInfo region) =>
        region.TwoLetterISORegionName is "US" or "CA" ? MarkdownPdfPaper.Letter : MarkdownPdfPaper.A4;
}
