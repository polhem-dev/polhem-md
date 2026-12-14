using Avalonia;

namespace PolhemMd.Theme;

/// <summary>
/// The column the preview's text is in: centred in a wide pane, no wider than a comfortable reading width. An exported
/// page lays its text out in the same column.
/// </summary>
/// <remarks>
/// The width is counted in the document's font size, so a line holds about as many characters at any size the user
/// chooses: 50 ems is about 50 CJK characters, or 100 Latin ones.
/// </remarks>
internal static class PreviewColumn
{
    /// <summary>The widest the text grows, in multiples of the document's font size.</summary>
    public const double TextWidthInEms = 50;

    /// <summary>The space at the left and the right of the text.</summary>
    public const double SidePadding = 32;

    /// <summary>The space above the text.</summary>
    public const double TopPadding = 20;

    /// <summary>The space below the text.</summary>
    public const double BottomPadding = 40;

    /// <summary>The space around the text, in the preview beside the editor and in the reader alike.</summary>
    public static Thickness TextPadding => new(SidePadding, TopPadding, SidePadding, BottomPadding);

    /// <summary>The widest the text itself grows, at the given font size.</summary>
    /// <param name="fontSize">The size of the document's text, in pixels.</param>
    public static double TextMaxWidth(double fontSize) => Math.Round(TextWidthInEms * fontSize);

    /// <summary>The widest the column grows, its padding included, at the given font size.</summary>
    /// <param name="fontSize">The size of the document's text, in pixels.</param>
    public static double MaxWidth(double fontSize) => TextMaxWidth(fontSize) + (2 * SidePadding);
}
