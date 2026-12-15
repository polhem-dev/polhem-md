using Avalonia;

namespace PolhemMd.Views;

/// <summary>Where a window goes on a screen.</summary>
internal static class WindowPlacement
{
    /// <summary>
    /// The bounds nearest to <paramref name="window"/> that lie inside <paramref name="workArea"/>: no larger than it,
    /// and moved only as far as it takes to bring every edge in. Both are in screen pixels and include the window's
    /// frame.
    /// </summary>
    public static PixelRect FitInside(PixelRect window, PixelRect workArea)
    {
        var width = Math.Min(window.Width, workArea.Width);
        var height = Math.Min(window.Height, workArea.Height);
        var x = Math.Clamp(window.X, workArea.X, workArea.Right - width);
        var y = Math.Clamp(window.Y, workArea.Y, workArea.Bottom - height);
        return new PixelRect(x, y, width, height);
    }
}
