using Avalonia.Threading;
using PolhemMd.Documents;

namespace PolhemMd.Views;

/// <summary>The tab's history: the documents it showed before, to go back to, and those it went back from.</summary>
internal sealed partial class DocumentView
{
    private readonly List<NavigationEntry> _back = [];
    private readonly List<NavigationEntry> _forward = [];

    // Set while the tab goes back or forward, so the document it leaves is not kept as if it went somewhere new.
    private bool _navigating;

    /// <summary>Whether the tab has a document to go back to.</summary>
    internal bool CanGoBack => _back.Count > 0;

    /// <summary>Whether the tab went back and can go forward again.</summary>
    internal bool CanGoForward => _forward.Count > 0;

    /// <summary>
    /// Goes back, or forward when <paramref name="forward"/> is set, to the document shown there, scrolled as it was. A
    /// document open in another tab is shown there instead. The document left is saved first, as when a file is clicked
    /// in the sidebar.
    /// </summary>
    internal async Task GoAsync(bool forward)
    {
        var (from, to) = forward ? (_forward, _back) : (_back, _forward);
        if (from.Count == 0)
        {
            return;
        }
        var entry = from[^1];
        if (FindOpenElsewhere(entry) is { } open)
        {
            open.HostWindow.ShowTab(open);
            open.HostWindow.Activate();
            return;
        }
        if (Place() is not { } here || !await LeaveAsync())
        {
            return;
        }
        _navigating = true;
        try
        {
            if (entry.Path is { } path)
            {
                await LoadFileAsync(path);
            }
            else if (entry.GitHubFile is { } file)
            {
                await OpenGitHubFileAsync(file);
            }
            else if (entry.Address is { } address)
            {
                await LoadAddressAsync(address);
            }
        }
        finally
        {
            _navigating = false;
        }
        // A document that could not be read again stays in the history, and the tab keeps the one it had.
        if (Place() is not { } now || !now.IsSameDocument(entry))
        {
            return;
        }
        from.RemoveAt(from.Count - 1);
        to.Add(here);
        ScrollTo(entry);
        _window.ShowDocumentState(this);
    }

    /// <summary>Keeps the document leaving the tab in its history, unless the tab is going back or forward.</summary>
    private void RememberLeaving(MarkdownDocument next)
    {
        if (_navigating || Place() is not { } here)
        {
            return;
        }
        var nextPlace = new NavigationEntry(next.Path, next.GitHub?.File, next.Address, 0, default);
        if (here.IsSameDocument(nextPlace))
        {
            return;
        }
        _back.Add(here);
        _forward.Clear();
    }

    /// <summary>Where the tab is: its document and how it is scrolled, or <see langword="null"/> for a document with no file or address.</summary>
    private NavigationEntry? Place()
    {
        if (_document.Path is null && _document.GitHub is null && _document.Address is null)
        {
            return null;
        }
        var preview = _reader.IsVisible && _reader.ScrollViewer is { } reader ? reader.Offset : _viewerScroll.Offset;
        return new NavigationEntry(_document.Path, _document.GitHub?.File, _document.Address, _editor.FirstVisibleSourceOffset, preview);
    }

    private DocumentView? FindOpenElsewhere(NavigationEntry entry)
    {
        DocumentView? open = null;
        if (entry.Path is { } path)
        {
            open = _appSession.FindDocument(path);
        }
        else if (entry.GitHubFile is { } file)
        {
            open = _appSession.FindDocument(file);
        }
        return open == this ? null : open;
    }

    /// <summary>
    /// Readies the document to leave the tab: a GitHub file's changes are kept as a draft, a Drive file's uploaded, and a
    /// file's saved.
    /// Returns whether it may leave.
    /// </summary>
    internal async Task<bool> LeaveAsync()
    {
        if (_document.GitHub is not null)
        {
            KeepGitHubDraftNow();
            return true;
        }
        if (_document.Drive is not null)
        {
            // The changes are uploaded as the file leaves; when that fails they stay in the draft.
            await UploadToDriveAsync(quiet: true);
            return true;
        }
        return !_document.IsDirty || await SaveAsync();
    }

    /// <summary>Scrolls the editor and the preview back to where the entry had them, once the new text is laid out.</summary>
    private void ScrollTo(NavigationEntry entry) =>
        Dispatcher.UIThread.Post(
            () =>
            {
                _editor.ScrollToSourceOffset(Math.Min(entry.EditorOffset, _document.Text.Length));
                if (_reader.IsVisible && _reader.ScrollViewer is { } reader)
                {
                    reader.Offset = entry.PreviewOffset;
                }
                else
                {
                    _viewerScroll.Offset = entry.PreviewOffset;
                }
            },
            DispatcherPriority.Loaded);
}
