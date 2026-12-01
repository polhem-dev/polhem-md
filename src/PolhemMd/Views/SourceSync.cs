using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Polhem.Markdown.Avalonia;

namespace PolhemMd.Views;

/// <summary>
/// Keeps the editor and the preview in step: the preview shows the editor's text a moment after typing stops,
/// scrolling either side brings the other to the same place in the source, and a command-click in the preview moves
/// the editor to the source of what was clicked.
/// </summary>
/// <remarks>
/// The side under the pointer, or the editor while it has the keyboard, leads; the other follows. Following only that
/// side keeps the two from scrolling each other back and forth. Adapted from the Polhem.Markdown gallery.
/// </remarks>
internal sealed class SourceSync
{
    private static readonly TimeSpan s_previewDelay = TimeSpan.FromMilliseconds(150);

    private readonly MarkdownEditor _editor;
    private readonly MarkdownViewer _viewer;
    private readonly ScrollViewer _viewerScroll;
    private readonly DispatcherTimer _preview;

    public SourceSync(MarkdownEditor editor, MarkdownViewer viewer, ScrollViewer viewerScroll)
    {
        _editor = editor;
        _viewer = viewer;
        _viewerScroll = viewerScroll;
        _preview = new DispatcherTimer(s_previewDelay, DispatcherPriority.Background, (_, _) => ShowPreview());

        editor.PropertyChanged += (_, e) =>
        {
            if (e.Property == MarkdownEditor.MarkdownProperty)
            {
                _preview.Stop();
                _preview.Start();
            }
            else if (e.Property == MarkdownEditor.FirstVisibleSourceOffsetProperty && EditorLeads)
            {
                ScrollViewerTo(editor.FirstVisibleSourceOffset);
            }
        };
        viewerScroll.ScrollChanged += (_, e) =>
        {
            // NOTE: when the preview takes new text, or the viewer is resized, the offset that comes with the change is
            // where the earlier layout left it, not a place the user scrolled to, and it may stand for other text now.
            // Only a scroll of the same content leads the editor.
            if (e.ExtentDelta.Y != 0 || e.ViewportDelta.Y != 0)
            {
                return;
            }
            if (!EditorLeads && ViewerSourceAtTop() is { } offset)
            {
                editor.ScrollToSourceOffset(offset);
            }
        };
        viewer.SourceRequested += (_, e) =>
        {
            if (!editor.IsVisible)
            {
                return;
            }
            editor.CaretOffset = e.SourceOffset;
            editor.ScrollToSourceOffset(e.SourceOffset);
            editor.Focus();
            e.Handled = true;
        };
    }

    private bool EditorLeads => !_viewerScroll.IsPointerOver && (_editor.IsPointerOver || _editor.IsKeyboardFocusWithin);

    private void ShowPreview()
    {
        _preview.Stop();
        _viewer.Markdown = _editor.Markdown;
    }

    private void ScrollViewerTo(int sourceOffset) => ScrollTo(_viewer, _viewerScroll, sourceOffset);

    private int? ViewerSourceAtTop() => SourceAtTop(_viewer, _viewerScroll);

    /// <summary>Scrolls a scroll viewer that holds the viewer so the source at the offset is at its top.</summary>
    public static void ScrollTo(MarkdownViewer viewer, ScrollViewer scroll, int sourceOffset)
    {
        if (viewer.GetVerticalOffset(sourceOffset) is { } y && scroll.Content is Visual content
            && viewer.TranslatePoint(new Point(0, y), content) is { } point)
        {
            scroll.Offset = new Vector(scroll.Offset.X, point.Y);
        }
    }

    /// <summary>The source offset of what is at the top of a scroll viewer that holds the viewer.</summary>
    public static int? SourceAtTop(MarkdownViewer viewer, ScrollViewer scroll) =>
        scroll.Content is Visual content && content.TranslatePoint(new Point(0, scroll.Offset.Y), viewer) is { } point
            ? viewer.GetSourceOffset(point.Y)
            : null;
}
