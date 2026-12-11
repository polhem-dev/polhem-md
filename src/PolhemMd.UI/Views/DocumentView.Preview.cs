using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Polhem.Markdown.Avalonia;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The preview's two homes. Beside the editor it is a plain scrolling column that follows the editor; when only the
/// preview shows, the same viewer moves into a <see cref="MarkdownReader"/>, which adds a table of contents of its
/// headings. The place being read goes with it either way.
/// </summary>
internal sealed partial class DocumentView
{
    /// <summary>Whether the preview is in the reader, with its table of contents, rather than beside the editor.</summary>
    internal bool PreviewHasOutline => _reader.Viewer is not null;

    internal MarkdownReader Reader => _reader;

    private MarkdownReader CreateReader()
    {
        var reader = new MarkdownReader
        {
            // The same column of text as beside the editor: the pane's reading width less its side padding.
            TextMaxWidth = PreviewColumn.TextMaxWidth,
            // A frame too narrow for the column takes the pin away; the setting stays for the frames that can pin it.
            CanPinOutline = _window.CanPinOutline,
            OutlinePinned = _appSession.Settings.PinOutline,
            IsVisible = false,
        };
        LocBindings.Bind(reader, MarkdownReader.OutlineLabelProperty, nameof(Strings.Reader_Outline));
        LocBindings.Bind(reader, MarkdownReader.PinOutlineLabelProperty, nameof(Strings.Reader_PinOutline));
        LocBindings.Bind(reader, MarkdownReader.UnpinOutlineLabelProperty, nameof(Strings.Reader_UnpinOutline));
        reader.PropertyChanged += (_, e) =>
        {
            // A frame too narrow to pin the outline leaves the setting to the frames that can.
            if (e.Property == MarkdownReader.OutlinePinnedProperty && _window.CanPinOutline && _appSession.Settings.PinOutline != reader.OutlinePinned)
            {
                _appSession.Settings.PinOutline = reader.OutlinePinned;
                _appSession.SaveSettings();
            }
        };
        return reader;
    }

    /// <summary>Moves the viewer into the reader or back beside the editor, keeping the place being read.</summary>
    private void ShowPreviewIn(Control home)
    {
        var toReader = home == _reader;
        if (toReader == PreviewHasOutline)
        {
            return;
        }
        var from = toReader ? _viewerScroll : _reader.ScrollViewer;
        // A preview at its top stays at the top: the first source offset may lie below a front matter or a margin.
        var offset = from is null || from.Offset.Y <= 0 ? null : SourceSync.SourceAtTop(_viewer, from);
        if (toReader)
        {
            _viewerColumn.Child = null;
            _reader.Viewer = _viewer;
        }
        else
        {
            _reader.Viewer = null;
            _viewerColumn.Child = _viewer;
        }
        _reader.IsVisible = toReader;
        _viewerScroll.IsVisible = !toReader;
        if (offset is { } source)
        {
            KeepPlace(toReader, source);
        }
    }

    /// <summary>Scrolls the preview in its new home, and the editor when it shows again, to the source offset.</summary>
    private void KeepPlace(bool inReader, int source)
    {
        if (!inReader)
        {
            _editor.ScrollToSourceOffset(source);
        }
        Dispatcher.UIThread.Post(() =>
        {
            if ((inReader ? _reader.ScrollViewer : _viewerScroll) is { } scroll)
            {
                SourceSync.ScrollTo(_viewer, scroll, source);
            }
        }, DispatcherPriority.Loaded);
    }

    /// <summary>Scrolls the preview beside the editor to a source offset; for tests.</summary>
    internal void ScrollPreviewTo(int sourceOffset)
    {
        _window.UpdateLayout();
        SourceSync.ScrollTo(_viewer, _viewerScroll, sourceOffset);
    }

    /// <summary>Scrolls the preview, wherever it is, back to the top, as when another document takes its place.</summary>
    private void ScrollPreviewToTop()
    {
        _viewerScroll.Offset = default;
        if (_reader.ScrollViewer is { } scroll)
        {
            scroll.Offset = default;
        }
    }
}
