using Avalonia;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class WindowPlacementTests
{
    private static readonly PixelRect s_workArea = new(0, 0, 1366, 728);

    [Fact(DisplayName = "A window already inside the work area stays where it is")]
    public void InsideStays()
    {
        var window = new PixelRect(100, 50, 800, 600);

        Assert.Equal(window, WindowPlacement.FitInside(window, s_workArea));
    }

    [Fact(DisplayName = "A window taller than the work area is shortened to it, with its top edge on the screen")]
    public void TallerIsShortened()
    {
        var fitted = WindowPlacement.FitInside(new PixelRect(83, -36, 1200, 800), s_workArea);

        Assert.Equal(new PixelRect(83, 0, 1200, 728), fitted);
    }

    [Fact(DisplayName = "A window larger than the work area both ways takes all of it")]
    public void LargerTakesAll()
    {
        var workArea = new PixelRect(0, 0, 1024, 728);

        Assert.Equal(workArea, WindowPlacement.FitInside(new PixelRect(-88, -36, 1200, 800), workArea));
    }

    [Fact(DisplayName = "A window that fits but hangs over an edge moves in without changing size")]
    public void OverhangMovesIn()
    {
        var fitted = WindowPlacement.FitInside(new PixelRect(900, 400, 800, 600), s_workArea);

        Assert.Equal(new PixelRect(566, 128, 800, 600), fitted);
    }

    [Fact(DisplayName = "A work area that does not start at the origin, as on a second screen, is respected")]
    public void SecondScreen()
    {
        var workArea = new PixelRect(1920, 40, 1280, 680);

        var fitted = WindowPlacement.FitInside(new PixelRect(1900, 0, 1200, 800), workArea);

        Assert.Equal(new PixelRect(1920, 40, 1200, 680), fitted);
    }
}
