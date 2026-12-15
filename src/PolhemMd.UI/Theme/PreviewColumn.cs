using Avalonia;
using PolhemMd.Settings;

namespace PolhemMd.Theme;

/// <summary>
/// The column the preview's text is in: centred in a wide pane, no wider than the reading width the user chose. An
/// exported page lays its text out in the same column.
/// </summary>
/// <remarks>
/// The width is counted in the document's font size, so a line holds about as many characters at any size the user
/// chooses: 50 ems is about 50 CJK characters, or 100 Latin ones. A pane narrower than the column shows the text at the
/// pane's width.
/// </remarks>
internal static class PreviewColumn
{
    /// <summary>The widest the text grows at <see cref="ReadingWidth.Standard"/>, in multiples of the font size.</summary>
    public const double StandardWidthInEms = 50;

    /// <summary>The widest the text grows at <see cref="ReadingWidth.Wide"/>, in multiples of the font size.</summary>
    public const double WideWidthInEms = 63;

    /// <summary>The space at the left and the right of the text.</summary>
    public const double SidePadding = 32;

    /// <summary>The space above the text.</summary>
    public const double TopPadding = 20;

    /// <summary>The space below the text.</summary>
    public const double BottomPadding = 40;

    /// <summary>The space around the text, in the preview beside the editor and in the reader alike.</summary>
    public static Thickness TextPadding => new(SidePadding, TopPadding, SidePadding, BottomPadding);

    /// <summary>
    /// The widest the text itself grows at the given reading width and font size; <see cref="double.PositiveInfinity"/>
    /// for <see cref="ReadingWidth.Full"/>, where it takes the pane.
    /// </summary>
    /// <param name="width">The reading width the user chose.</param>
    /// <param name="fontSize">The size of the document's text, in pixels.</param>
    public static double TextMaxWidth(ReadingWidth width, double fontSize) => width switch
    {
        ReadingWidth.Wide => Math.Round(WideWidthInEms * fontSize),
        ReadingWidth.Full => double.PositiveInfinity,
        _ => Math.Round(StandardWidthInEms * fontSize),
    };

    /// <summary>The widest the column grows, its padding included, at the given reading width and font size.</summary>
    /// <param name="width">The reading width the user chose.</param>
    /// <param name="fontSize">The size of the document's text, in pixels.</param>
    public static double MaxWidth(ReadingWidth width, double fontSize) => TextMaxWidth(width, fontSize) + (2 * SidePadding);
}
