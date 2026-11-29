using Avalonia.Media;

namespace PolhemMd.Theme;

/// <summary>
/// The icons the app draws, from Lucide (https://lucide.dev, ISC License; see THIRD-PARTY-NOTICES.md). Each is the path
/// data of the icon's SVG on its 24-unit grid, drawn by <see cref="IconGlyph"/> with Lucide's 2-unit round stroke.
/// </summary>
/// <remarks>Only the icons the app uses are here; add one by copying the path data of its SVG.</remarks>
internal static class AppIcons
{
    public static Geometry Plus { get; } = StreamGeometry.Parse("M5 12h14 M12 5v14");

    public static Geometry Minus { get; } = StreamGeometry.Parse("M5 12h14");
}
