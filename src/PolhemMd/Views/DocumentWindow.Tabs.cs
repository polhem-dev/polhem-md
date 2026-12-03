using Avalonia.Input;
using PolhemMd.Settings;

namespace PolhemMd.Views;

/// <summary>The window's tabs: adding one, showing one, moving between them, and closing one.</summary>
internal sealed partial class DocumentWindow
{
    /// <summary>The tabs, in the order the tab bar shows them.</summary>
    internal IReadOnlyList<DocumentView> Tabs => _tabs;

    /// <summary>The tabs' names as the tab bar shows them; for tests.</summary>
    internal IReadOnlyList<string> TabNames => _tabBar.Names;

    /// <summary>Whether the tab bar shows, which it does in Edit only; for tests.</summary>
    internal bool ShowsTabBar => _tabBar.IsVisible;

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
        view.ApplyMode(_mode);
        _chatPanel.Show(view);
        HighlightInSidebar(view.Document);
        _chatPanel.ShowReferences(view.OtherIncludedFiles());
        ShowDocumentState(view);
        ViewChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Opens a new, empty document to write in, in a new tab; in Read the window switches to Edit first, where the
    /// document can be written.
    /// </summary>
    public void NewDocument()
    {
        if (_mode == DocumentMode.Read)
        {
            SetMode(DocumentMode.Edit);
        }
        NewTab();
        _active.FocusEditor();
    }

    /// <summary>
    /// Shows the tab <paramref name="step"/> places on from the one shown, going round at the ends. Read has no tabs to
    /// move between.
    /// </summary>
    public void ShowNextTab(int step)
    {
        if (_mode == DocumentMode.Read)
        {
            return;
        }
        var count = _tabs.Count;
        ShowTab(_tabs[(((_tabs.IndexOf(_active) + step) % count) + count) % count]);
    }

    /// <summary>
    /// Shows the tab at <paramref name="number"/>, counted from 1, as Cmd+1 to Cmd+8 do; Cmd+9 shows the last tab, as in
    /// a browser. Read has no tabs to move between.
    /// </summary>
    public void ShowTabNumber(int number)
    {
        if (_mode == DocumentMode.Read || number < 1)
        {
            return;
        }
        if (number == 9 || number > _tabs.Count)
        {
            if (number == 9)
            {
                ShowTab(_tabs[^1]);
            }
            return;
        }
        ShowTab(_tabs[number - 1]);
    }

    /// <summary>
    /// Binds the keys that have no menu item of their own: Cmd+1 to Cmd+9 for the tabs, and Cmd+E for Read and Edit,
    /// whose menu items are a pair of choices.
    /// </summary>
    private void BindTabKeys()
    {
        for (var number = 1; number <= 9; number++)
        {
            var shown = number;
            KeyBindings.Add(new KeyBinding { Gesture = Shortcuts.Command(Key.D0 + number), Command = new RelayCommand(() => ShowTabNumber(shown)) });
        }
        KeyBindings.Add(new KeyBinding { Gesture = ModeGesture, Command = new RelayCommand(ToggleMode) });
    }

    /// <summary>
    /// Opens a file from outside the window, such as File > Open, a drop or the system: in Edit in a new tab, and in
    /// Read in place of the document shown, as a link would.
    /// </summary>
    internal Task OpenFromOutsideAsync(string path) =>
        _mode == DocumentMode.Read ? OpenFileHereAsync(path, inNewTab: false) : OpenInNewTabAsync(path);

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
