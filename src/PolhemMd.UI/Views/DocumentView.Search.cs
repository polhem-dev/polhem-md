using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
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
                    // NOTE: the editor brings the selection just into view with the heights it guesses for lines it
                    // has not laid out. Once laid out, wrapped lines above the match grow and push it out of view
                    // again, so its line is put near the top instead, and again once the lines there are laid out.
                    ScrollEditorNear(match.Offset);
                    Dispatcher.UIThread.Post(() => ScrollEditorNear(match.Offset), DispatcherPriority.Background);
                }
                _editor.Focus();
            }
            else
            {
                HighlightInPreview(hit, matches.Count, index, match.Offset);
            }
        }, DispatcherPriority.Loaded);
    }

    /// <summary>How many lines of the text ahead of a match show above it in the editor.</summary>
    private const int MatchContextLines = 2;

    /// <summary>How long the preview keeps a match in view while what is above it, such as an image, takes its size.</summary>
    private static readonly TimeSpan s_matchSettling = TimeSpan.FromSeconds(5);

    /// <summary>Scrolls the editor so the line at <paramref name="offset"/> shows near the top, a few lines below it.</summary>
    private void ScrollEditorNear(int offset)
    {
        var text = _editor.Markdown ?? string.Empty;
        var start = Math.Min(offset, text.Length);
        for (var i = 0; i <= MatchContextLines && start > 0; i++)
        {
            start = Math.Max(0, text.LastIndexOf('\n', start - 1));
        }
        _editor.ScrollToSourceOffset(start > 0 ? start + 1 : 0);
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
            var scroll = _reader.IsVisible ? _reader.ScrollViewer : _viewerScroll;
            void Reveal()
            {
                if (_viewer.Find(hit.Query, hit.MatchCase) == sourceCount)
                {
                    for (var i = 0; i < index; i++)
                    {
                        _viewer.FindNext();
                    }
                }
                else if (scroll is not null)
                {
                    SourceSync.ScrollTo(_viewer, scroll, offset);
                }
            }
            Reveal();
            if (scroll is not null)
            {
                KeepInView(scroll, Reveal);
            }
        }, DispatcherPriority.Background);
    }

    /// <summary>
    /// Goes to the match again each time the preview's content changes its height, as when an image above it loads,
    /// for a few seconds or until the user scrolls, clicks or types.
    /// </summary>
    private void KeepInView(ScrollViewer scroll, Action reveal)
    {
        _stopKeepingInView?.Invoke();
        var document = _document;
        var until = Environment.TickCount64 + (long)s_matchSettling.TotalMilliseconds;
        var revealing = false;
        void OnChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
        {
            if (e.Property != ScrollViewer.ExtentProperty || revealing)
            {
                return;
            }
            if (Environment.TickCount64 > until || _document != document)
            {
                Stop();
                return;
            }
            revealing = true;
            Dispatcher.UIThread.Post(() =>
            {
                reveal();
                revealing = false;
            }, DispatcherPriority.Background);
        }
        void OnUser(object? sender, RoutedEventArgs e) => Stop();
        void Stop()
        {
            _stopKeepingInView = null;
            scroll.PropertyChanged -= OnChanged;
            scroll.RemoveHandler(PointerWheelChangedEvent, OnUser);
            scroll.RemoveHandler(PointerPressedEvent, OnUser);
            RemoveHandler(KeyDownEvent, OnUser);
        }
        _stopKeepingInView = Stop;
        scroll.PropertyChanged += OnChanged;
        scroll.AddHandler(PointerWheelChangedEvent, OnUser, RoutingStrategies.Tunnel, handledEventsToo: true);
        scroll.AddHandler(PointerPressedEvent, OnUser, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(KeyDownEvent, OnUser, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    // Stops keeping the match chosen last in view, when one is still kept there.
    private Action? _stopKeepingInView;

    /// <summary>The position of the preview's current find match, from 1, and how many there are; for tests.</summary>
    internal (int Current, int Count) PreviewFind => (_viewer.CurrentFindMatch, _viewer.FindMatchCount);
}
