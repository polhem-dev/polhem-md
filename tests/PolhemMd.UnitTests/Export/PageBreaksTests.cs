using PolhemMd.Export;

namespace PolhemMd.UnitTests.Export;

public sealed class PageBreaksTests
{
    /// <summary>Lines of 20 from the top, with no gap between them.</summary>
    private static List<(double Top, double Bottom)> Lines(int count, double start = 0) =>
        [.. Enumerable.Range(0, count).Select(i => (start + i * 20.0, start + i * 20.0 + 20))];

    [Fact(DisplayName = "A column shorter than a page is one page")]
    public void OnePage() =>
        Assert.Equal([0.0], PageBreaks.Choose(90, 100, Lines(4), [], 0));

    [Fact(DisplayName = "A page ends between lines, never through one")]
    public void BetweenLines()
    {
        // Lines of 30 put a line across each page's bottom at 100.
        var lines = Enumerable.Range(0, 10).Select(i => (i * 30.0, i * 30.0 + 30)).ToList();

        Assert.Equal([0.0, 90, 180, 270], PageBreaks.Choose(300, 100, lines, [], 0));
    }

    [Fact(DisplayName = "An image that would cross the bottom starts the next page")]
    public void ImageMovesDown()
    {
        var extents = Lines(3);
        extents.Add((70, 150));

        Assert.Equal([0.0, 70], PageBreaks.Choose(150, 100, extents, [], 0));
    }

    [Fact(DisplayName = "Something taller than a page is cut where the page ends, as nothing can keep it whole")]
    public void TallerThanAPage() =>
        Assert.Equal([0.0, 100, 200], PageBreaks.Choose(250, 100, [(0, 250)], [], 0));

    [Fact(DisplayName = "A heading near the bottom moves to the next page with what follows it")]
    public void HeadingKeepsWithNext()
    {
        // A heading at 80 would leave it and one line at the bottom of the first page.
        var tops = PageBreaks.Choose(200, 100, Lines(10), [80], 40);

        Assert.Equal(80, tops[1]);
    }

    [Fact(DisplayName = "A heading with enough after it stays where it is")]
    public void HeadingWithRoom() =>
        Assert.Equal(100, PageBreaks.Choose(200, 100, Lines(10), [40], 40)[1]);

    [Fact(DisplayName = "A heading at a page's top does not move it")]
    public void HeadingAtTop() =>
        Assert.Equal([0.0, 100], PageBreaks.Choose(180, 100, Lines(9), [0], 40));
}
