using Avalonia;
using PolhemMd.Settings;

namespace PolhemMd.Theme;

/// <summary>
/// The column the preview's text is in: centred in a wide pane, no wider than the reading width the user chose. An
/// exported page lays its text out in the same column.
/// </summary>
/// <remarks>
/// The width is in pixels whatever the font size, as a page on the web keeps its column when its text is larger. A pane
/// narrower than the column shows the text at the pane's width.
/// </remarks>
internal static class PreviewColumn
{
    /// <summary>The widest the text grows at <see cref="ReadingWidth.Standard"/>.</summary>
    public const double StandardTextWidth = 756;

    /// <summary>The widest the text grows at <see cref="ReadingWidth.Wide"/>.</summary>
    public const double WideTextWidth = 1012;

    /// <summary>The space at the left and the right of the text.</summary>
    public const double SidePadding = 32;

    /// <summary>The space above the text.</summary>
    public const double TopPadding = 20;

    /// <summary>The space below the text.</summary>
    public const double BottomPadding = 40;

    /// <summary>The space around the text, in the preview beside the editor and in the reader alike.</summary>
    public static Thickness TextPadding => new(SidePadding, TopPadding, SidePadding, BottomPadding);

    /// <summary>
    /// The widest the text itself grows at the given reading width; <see cref="double.PositiveInfinity"/> for
    /// <see cref="ReadingWidth.Full"/>, where it takes the pane.
    /// </summary>
    public static double TextMaxWidth(ReadingWidth width) => width switch
    {
        ReadingWidth.Wide => WideTextWidth,
        ReadingWidth.Full => double.PositiveInfinity,
        _ => StandardTextWidth,
    };

    /// <summary>The widest the column grows, its padding included, at the given reading width.</summary>
    public static double MaxWidth(ReadingWidth width) => TextMaxWidth(width) + (2 * SidePadding);
}
