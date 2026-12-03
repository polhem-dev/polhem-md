namespace PolhemMd.Views;

/// <summary>The window's tabs: adding one, showing one, moving between them, and closing one.</summary>
internal sealed partial class DocumentWindow
{
    /// <summary>The tabs, in the order the tab bar shows them.</summary>
    internal IReadOnlyList<DocumentView> Tabs => _tabs;

    /// <summary>The tabs' names as the tab bar shows them; for tests.</summary>
    internal IReadOnlyList<string> TabNames => _tabBar.Names;

    /// <summary>Opens a tab with a new, empty document after the tab shown, and shows it.</summary>
    public DocumentView NewTab()
    {
        var view = new DocumentView(_workspace, this);
        _tabs.Insert(_tabs.IndexOf(_active) + 1, view);
        _documents.Children.Add(view);
        ShowTab(view);
        return view;
    }

    /// <summary>Shows the tab, with its document's conversation in the chat.</summary>
    public void ShowTab(DocumentView view)
    {
        if (view != _active)
        {
            _active.FlushAutoSave();
            _active = view;
        }
        foreach (var tab in _tabs)
        {
            tab.IsVisible = tab == view;
        }
        view.ApplyViewMode(_viewMode);
        _chatPanel.Show(view);
        HighlightInSidebar(view.Document);
        _chatPanel.ShowReferences(view.OtherIncludedFiles());
        ShowDocumentState(view);
        ViewChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Shows the tab <paramref name="step"/> places on from the one shown, going round at the ends.</summary>
    public void ShowNextTab(int step)
    {
        var count = _tabs.Count;
        ShowTab(_tabs[(((_tabs.IndexOf(_active) + step) % count) + count) % count]);
    }

    /// <summary>Closes the tab shown.</summary>
    public void CloseTab() => _ = CloseTabAsync(_active);

    /// <summary>
    /// Closes the tab, first asking about changes not saved as closing the window does. The last tab leaves a new, empty
    /// document in the window. Returns whether it closed.
    /// </summary>
    internal async Task<bool> CloseTabAsync(DocumentView view)
    {
        if (view.HasChangesToAskAbout())
        {
            ShowTab(view);
            if (!await view.ConfirmCloseAsync())
            {
                return false;
            }
        }
        var index = _tabs.IndexOf(view);
        if (index < 0)
        {
            return true;
        }
        if (_tabs.Count == 1)
        {
            NewTab();
        }
        _tabs.Remove(view);
        _documents.Children.Remove(view);
        _chatPanel.Forget(view);
        view.Dispose();
        if (view == _active)
        {
            _active = _tabs[Math.Min(index, _tabs.Count - 1)];
        }
        ShowTab(_active);
        return true;
    }

    /// <summary>
    /// Opens the file in a new tab, or in the tab shown while that holds only a new, untouched document. A tab whose file
    /// could not be read is closed again.
    /// </summary>
    internal async Task OpenInNewTabAsync(string path)
    {
        var added = !_active.IsBlank;
        var view = added ? NewTab() : _active;
        await view.LoadFileAsync(path);
        if (added && view.IsBlank && _tabs.Contains(view))
        {
            await CloseTabAsync(view);
        }
    }
}
