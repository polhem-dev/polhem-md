using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Skia.Helpers;
using Avalonia.VisualTree;
using Polhem.Markdown.Avalonia;
using SkiaSharp;

namespace PolhemMd.Export;

/// <summary>
/// Writes a laid-out <see cref="MarkdownViewer"/> as the pages of a PDF, drawn by Skia as the preview is, so the PDF
/// looks as Read does and its text can be searched and copied.
/// </summary>
/// <remarks>
/// The viewer is laid out as one column of the page's width; the pages are slices of it. A page ends between lines,
/// images and other blocks, as <see cref="PageBreaks"/> chooses from the lines and leaf controls of the viewer's
/// visual tree. Links to web addresses can be clicked; links inside the document cannot, as the viewer does not say
/// where they lead.
/// </remarks>
internal static class PdfExport
{
    /// <summary>The extension of an exported PDF.</summary>
    public const string Extension = "pdf";

    /// <summary>
    /// How large one of the viewer's units is printed, in points: 96 units to the inch on screen are 72 points to the
    /// inch on paper, as a browser prints a page.
    /// </summary>
    public const double Scale = 0.75;

    private static readonly Vector s_dpi = new(96, 96);

    /// <summary>The width, in the viewer's units, to lay the viewer out at for <paramref name="paper"/>.</summary>
    public static double ColumnWidth(PdfPaper paper) => paper.TextWidth / Scale;

    /// <summary>Writes the viewer's pages.</summary>
    /// <param name="viewer">The viewer, laid out at <see cref="ColumnWidth"/> with its images loaded.</param>
    /// <param name="paper">The paper.</param>
    /// <param name="title">The PDF's title.</param>
    /// <param name="fontSize">The size of the text, which sets how much follows a heading on its page.</param>
    public static async Task<byte[]> WriteAsync(MarkdownViewer viewer, PdfPaper paper, string title, double fontSize)
    {
        HideScreenControls(viewer);
        var height = viewer.Bounds.Height;
        var pageHeight = paper.TextHeight / Scale;
        var headings = viewer.Headings
            .Select(h => viewer.GetVerticalOffset(h.SourceOffset))
            .OfType<double>()
            .ToList();
        var tops = PageBreaks.Choose(height, pageHeight, Unbreakable(viewer), headings, fontSize * 4);
        var links = Links(viewer);

        using var stream = new MemoryStream();
        // NOTE: the metadata starts from Skia's defaults. A new value leaves its other fields at zero, with which Skia
        // draws nothing on the pages.
        var metadata = SKDocumentPdfMetadata.Default;
        metadata.Title = title;
        metadata.Creator = "Polhem MD";
        using (var document = SKDocument.CreatePdf(stream, metadata))
        {
            var transform = viewer.RenderTransform;
            var origin = viewer.RenderTransformOrigin;
            viewer.RenderTransformOrigin = RelativePoint.TopLeft;
            try
            {
                for (var page = 0; page < tops.Count; page++)
                {
                    var top = tops[page];
                    var bottom = page + 1 < tops.Count ? tops[page + 1] : height;
                    var canvas = document.BeginPage(paper.Width, paper.Height);
                    canvas.Save();
                    canvas.ClipRect(SKRect.Create(PdfPaper.Margin, PdfPaper.Margin, paper.TextWidth, (float)((bottom - top) * Scale)));
                    // NOTE: Avalonia replaces the canvas's matrix with its own, so the page's offset, scale and margin
                    // reach the drawing as the viewer's render transform.
                    viewer.RenderTransform = new MatrixTransform(
                        Matrix.CreateTranslation(0, -top) * Matrix.CreateScale(Scale, Scale) * Matrix.CreateTranslation(PdfPaper.Margin, PdfPaper.Margin));
                    await DrawingContextHelper.RenderAsync(canvas, viewer, new Rect(0, 0, paper.Width, paper.Height), s_dpi);
                    canvas.Restore();
                    canvas.ResetMatrix();
                    foreach (var (bounds, uri) in links)
                    {
                        var visible = bounds.Intersect(new Rect(0, top, bounds.Right, bottom - top));
                        if (visible.Height > 0)
                        {
                            canvas.DrawUrlAnnotation(
                                SKRect.Create(
                                    (float)(PdfPaper.Margin + visible.X * Scale),
                                    (float)(PdfPaper.Margin + (visible.Y - top) * Scale),
                                    (float)(visible.Width * Scale),
                                    (float)(visible.Height * Scale)),
                                uri.AbsoluteUri);
                        }
                    }
                    document.EndPage();
                }
            }
            finally
            {
                viewer.RenderTransform = transform;
                viewer.RenderTransformOrigin = origin;
            }
            document.Close();
        }
        return PdfTextLayer.RepairRadicals(stream.ToArray());
    }

    /// <summary>
    /// Hides what a block shows only for using it on screen, which does nothing on paper: buttons, such as a code
    /// block's copy button, and the scroll bars of a wide table or code block.
    /// </summary>
    private static void HideScreenControls(Visual viewer)
    {
        // A task list's check box is a toggle button, and stays.
        foreach (var control in viewer.GetVisualDescendants().OfType<Control>().Where(c => c is ScrollBar or Button and not ToggleButton))
        {
            control.Opacity = 0;
        }
    }

    /// <summary>
    /// The vertical extents a page must not end inside, in the viewer's coordinates: each line of a text, and each
    /// control drawn whole, such as an image, a formula or a diagram.
    /// </summary>
    internal static List<(double Top, double Bottom)> Unbreakable(Visual viewer)
    {
        var extents = new List<(double Top, double Bottom)>();
        Visit(viewer, viewer, extents);
        return extents;
    }

    private static void Visit(Visual parent, Visual viewer, List<(double Top, double Bottom)> extents)
    {
        // A scroll bar runs the length of what it scrolls, and is not drawn on paper.
        foreach (var child in parent.GetVisualChildren().Where(c => c.IsVisible && c.Opacity > 0 && c.Bounds.Height > 0 && c is not ScrollBar))
        {
            if (child is TextBlock text)
            {
                AddLines(text, viewer, extents);
            }
            else if (!child.GetVisualChildren().Any())
            {
                if (child.TranslatePoint(default, viewer) is { } start)
                {
                    extents.Add((start.Y, start.Y + child.Bounds.Height));
                }
            }
            else
            {
                Visit(child, viewer, extents);
            }
        }
    }

    private static void AddLines(TextBlock text, Visual viewer, List<(double Top, double Bottom)> extents)
    {
        if (text.TranslatePoint(new Point(0, text.Padding.Top), viewer) is not { } start)
        {
            return;
        }
        var y = start.Y;
        foreach (var height in text.TextLayout.TextLines.Select(line => line.Height))
        {
            extents.Add((y, y + height));
            y += height;
        }
    }

    /// <summary>
    /// Each link to a web page or an email address, with where it shows in the viewer's coordinates.
    /// </summary>
    /// <remarks>
    /// NOTE: the viewer offers no list of its links, but gives each one to assistive technologies as a hyperlink that
    /// can be invoked, which raises <see cref="MarkdownViewer.LinkActivated"/> with its address. Each is invoked once
    /// and the event is marked handled, so nothing opens.
    /// </remarks>
    internal static List<(Rect Bounds, Uri Uri)> Links(MarkdownViewer viewer)
    {
        var links = new List<(Rect Bounds, Uri Uri)>();
        Uri? activated = null;
        void OnActivated(object? sender, MarkdownLinkActivatedEventArgs e)
        {
            activated = e.Uri;
            e.Handled = true;
        }

        viewer.LinkActivated += OnActivated;
        try
        {
            foreach (var control in viewer.GetVisualDescendants().OfType<Control>().Where(c => c.Focusable).ToList())
            {
                var peer = ControlAutomationPeer.CreatePeerForElement(control);
                if (peer.GetAutomationControlType() != AutomationControlType.Hyperlink || peer is not IInvokeProvider link)
                {
                    continue;
                }
                activated = null;
                link.Invoke();
                if (activated is { IsAbsoluteUri: true } uri
                    && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeMailto)
                    && control.TranslatePoint(default, viewer) is { } start)
                {
                    links.Add((new Rect(start, control.Bounds.Size), uri));
                }
            }
        }
        finally
        {
            viewer.LinkActivated -= OnActivated;
        }
        return links;
    }
}
