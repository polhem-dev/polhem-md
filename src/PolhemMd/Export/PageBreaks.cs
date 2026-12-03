namespace PolhemMd.Export;

/// <summary>Where the pages of a document laid out as one long column begin.</summary>
internal static class PageBreaks
{
    private const double Tolerance = 0.5;

    /// <summary>
    /// The top of each page: a page ends at the last place above its bottom that cuts through none of
    /// <paramref name="unbreakable"/>, such as a line of text or an image, and a heading that would end a page with
    /// less than <paramref name="keepAfterHeading"/> of what follows it starts the next page instead. Only something
    /// taller than a page, which no break can keep whole, is cut where the page ends.
    /// </summary>
    /// <param name="height">The height of the whole column.</param>
    /// <param name="pageHeight">The height of a page's text area.</param>
    /// <param name="unbreakable">The vertical extents a break must not fall inside.</param>
    /// <param name="headings">The top of each heading.</param>
    /// <param name="keepAfterHeading">How much of what follows a heading must be on the heading's page.</param>
    public static IReadOnlyList<double> Choose(
        double height,
        double pageHeight,
        IReadOnlyList<(double Top, double Bottom)> unbreakable,
        IReadOnlyList<double> headings,
        double keepAfterHeading)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageHeight);
        var tops = new List<double> { 0 };
        var top = 0.0;
        while (height - top > pageHeight + Tolerance)
        {
            var end = top + pageHeight;
            var cut = Clear(end, top, unbreakable);
            foreach (var heading in headings)
            {
                if (heading > top + Tolerance && heading < cut && cut - heading < keepAfterHeading)
                {
                    cut = Clear(heading, top, unbreakable);
                    break;
                }
            }
            if (cut <= top + Tolerance)
            {
                cut = end;
            }
            tops.Add(cut);
            top = cut;
        }
        return tops;
    }

    /// <summary>The highest place at or above <paramref name="at"/> that cuts through nothing starting below the page's top.</summary>
    private static double Clear(double at, double top, IReadOnlyList<(double Top, double Bottom)> unbreakable)
    {
        bool moved;
        do
        {
            moved = false;
            foreach (var (start, bottom) in unbreakable)
            {
                if (start > top + Tolerance && start < at - Tolerance && bottom > at + Tolerance)
                {
                    at = start;
                    moved = true;
                }
            }
        }
        while (moved);
        return at;
    }
}
