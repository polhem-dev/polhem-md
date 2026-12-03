using System.Globalization;

namespace PolhemMd.Export;

/// <summary>The paper an exported PDF is laid out on, in points, with the same margin on every side.</summary>
internal sealed record PdfPaper(float Width, float Height)
{
    public static PdfPaper A4 { get; } = new(595.28f, 841.89f);

    public static PdfPaper Letter { get; } = new(612, 792);

    /// <summary>The margin, 2 cm.</summary>
    public const float Margin = 56.69f;

    public float TextWidth => Width - 2 * Margin;

    public float TextHeight => Height - 2 * Margin;

    /// <summary>Letter in the United States and Canada, where it is the usual paper, and A4 elsewhere.</summary>
    public static PdfPaper For(RegionInfo region) => region.TwoLetterISORegionName is "US" or "CA" ? Letter : A4;
}
