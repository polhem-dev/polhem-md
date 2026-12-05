using Avalonia.Threading;
using PolhemMd.Folders;
using PolhemMd.Settings;

namespace PolhemMd.Views;

/// <summary>Showing a match the folder search found in the document.</summary>
internal sealed partial class DocumentView
{
    /// <summary>
    /// Goes to a match the folder search found: in Edit it selects the match in the editor, and in Read it scrolls the
    /// preview to it and highlights it with the preview's find. The match is looked for again in the document's text,
    /// which may have changed since the search.
    /// </summary>
    internal void ShowSearchMatch(FolderSearchHit hit)
    {
        var matches = FolderSearch.FindAll(_document.Text, hit.Query, hit.MatchCase);
        var index = FolderSearch.Nearest(matches, hit.Match);
        if (index < 0)
        {
            return;
        }
        var match = matches[index];
        // The document has just been loaded, so the match is shown once the view is laid out.
        Dispatcher.UIThread.Post(() =>
        {
            if (_window.Mode == DocumentMode.Edit)
            {
                if (match.Offset + match.Length <= (_editor.Markdown ?? string.Empty).Length)
                {
                    _editor.Select(match.Offset, match.Length);
                }
                _editor.Focus();
            }
            else
            {
                HighlightInPreview(hit, matches.Count, index, match.Offset);
            }
        }, DispatcherPriority.Loaded);
    }

    /// <summary>
    /// Highlights the matches in the preview with its find bar and goes to the one chosen. The preview finds in the
    /// rendered text, which can hold fewer matches than the source, as when one is in a link's address; then the
    /// preview scrolls to the match's place in the source instead.
    /// </summary>
    private void HighlightInPreview(FolderSearchHit hit, int sourceCount, int index, int offset)
    {
        // The find bar finds what it is given with its own options once it has handled the text; the find with the
        // search's options comes after that.
        _viewer.OpenFind(hit.Query);
        Dispatcher.UIThread.Post(() =>
        {
            var count = _viewer.Find(hit.Query, hit.MatchCase);
            if (count == sourceCount)
            {
                for (var i = 0; i < index; i++)
                {
                    _viewer.FindNext();
                }
            }
            else if ((_reader.IsVisible ? _reader.ScrollViewer : _viewerScroll) is { } scroll)
            {
                SourceSync.ScrollTo(_viewer, scroll, offset);
            }
        }, DispatcherPriority.Background);
    }

    /// <summary>The position of the preview's current find match, from 1, and how many there are; for tests.</summary>
    internal (int Current, int Count) PreviewFind => (_viewer.CurrentFindMatch, _viewer.FindMatchCount);
}
