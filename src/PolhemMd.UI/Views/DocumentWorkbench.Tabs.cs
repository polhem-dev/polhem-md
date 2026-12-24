using Avalonia.Controls;
using Avalonia.Input;
using PolhemMd.Documents;
using PolhemMd.Settings;

namespace PolhemMd.Views;

/// <summary>The workbench's tabs: adding one, showing one, moving between them, and closing one.</summary>
internal sealed partial class DocumentWorkbench
{
    /// <summary>The tabs, in the order the tab bar shows them.</summary>
    internal IReadOnlyList<DocumentView> Tabs => _tabs;

    /// <summary>The tabs' names as the tab bar shows them; for tests.</summary>
    internal IReadOnlyList<string> TabNames => _tabBar.Names;

    /// <summary>The branch each tab is marked with, as the tab bar shows it; for tests.</summary>
    internal IReadOnlyList<string?> TabBranchMarks => _tabBar.BranchMarks;

    /// <summary>Whether the tab bar shows, which it does in Edit only; for tests.</summary>
    internal bool ShowsTabBar => _tabBar.IsVisible;

    /// <summary>Opens a tab with a new, empty document after the tab shown, and shows it.</summary>
    public DocumentView NewTab()
    {
        var view = new DocumentView(_appSession, this);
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
            _ = view.CheckDriveFileAsync();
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
    /// Opens a new, empty document to write in, in a new tab; in Read the workbench switches to Edit first, where the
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
    /// The keys that have no menu item of their own: Cmd+1 to Cmd+9 for the tabs, and Cmd+E for Read and Edit, whose
    /// menu items are a pair of choices. They are bound on the top level, which a key goes to when nothing has the focus.
    /// </summary>
    private readonly List<KeyBinding> _tabKeys = [];

    private void BindTabKeys()
    {
        for (var number = 1; number <= 9; number++)
        {
            var shown = number;
            _tabKeys.Add(new KeyBinding { Gesture = Shortcuts.Command(Key.D0 + number), Command = new RelayCommand(() => ShowTabNumber(shown)) });
        }
        _tabKeys.Add(new KeyBinding { Gesture = ModeGesture, Command = new RelayCommand(ToggleMode) });
    }

    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (TopLevel.GetTopLevel(this) is { } top)
        {
            top.KeyBindings.AddRange(_tabKeys);
            top.AddHandler(PointerMovedEvent, OnPointerMovedForSidebar, Avalonia.Interactivity.RoutingStrategies.Tunnel, handledEventsToo: true);
            top.AddHandler(KeyDownEvent, OnKeyDownForSidebar, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        }
    }

    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is { } top)
        {
            foreach (var binding in _tabKeys)
            {
                top.KeyBindings.Remove(binding);
            }
            top.RemoveHandler(PointerMovedEvent, OnPointerMovedForSidebar);
            top.RemoveHandler(KeyDownEvent, OnKeyDownForSidebar);
        }
        base.OnDetachedFromVisualTree(e);
    }

    /// <summary>
    /// Opens a file from outside the workbench, such as File > Open, a drop or the system: in Edit in a tab of its own, and
    /// in Read in place of the document shown.
    /// </summary>
    internal Task OpenFromOutsideAsync(string path) => OpenInTabAsync(preview: false, view => view.LoadFileAsync(path));

    /// <summary>Closes the tab shown.</summary>
    public void CloseTab() => _ = CloseTabAsync(_active);

    /// <summary>
    /// Closes the tab, first asking about changes not saved as closing the window does. The last tab leaves a new, empty
    /// document in the workbench. Returns whether it closed.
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
        RemoveTab(view);
        return true;
    }

    /// <summary>
    /// Opens the texts kept in an earlier run in tabs, a blank tab taking the first, and shows the last
    /// (polhem-dev/polhem-md#304).
    /// </summary>
    internal async Task RestoreUnsavedAsync(IReadOnlyList<UnsavedText> kept)
    {
        DocumentView? last = null;
        foreach (var text in kept)
        {
            last = _active.IsBlank ? _active : NewTab();
            await last.RestoreUnsavedAsync(text);
        }
        if (last is not null)
        {
            ShowTab(last);
        }
    }

    /// <inheritdoc/>
    Task IDocumentFrame.CloseDocumentAsync(DocumentView view) => CloseTabAsync(view);

    /// <summary>Closes the tab without asking about its changes, which the caller did. The last tab leaves a new, empty document.</summary>
    private void RemoveTab(DocumentView view)
    {
        var index = _tabs.IndexOf(view);
        if (index < 0)
        {
            return;
        }
        if (_tabs.Count == 1)
        {
            NewTab();
        }
        _tabs.Remove(view);
        _documents.Children.Remove(view);
        _chatPanel.Forget(view);
        view.OnClosing();
        view.Dispose();
        if (view == _active)
        {
            _active = _tabs[Math.Min(index, _tabs.Count - 1)];
        }
        ShowTab(_active);
    }

    /// <summary>
    /// Opens a document in the tab <paramref name="load"/> is given. In Edit that is the preview tab when
    /// <paramref name="preview"/> is set and the workbench has one, and else a new tab; in Read, which shows one document at
    /// a time, it is the tab shown. The tab shown takes the document anyway while it holds only a new, untouched
    /// document, and a new document with text keeps its tab, as it has no file to come back to. The document that
    /// leaves a tab is readied first: a file's changes are saved and a GitHub file's kept as a draft. A new tab whose
    /// document could not be read is closed again.
    /// </summary>
    internal async Task OpenInTabAsync(bool preview, Func<DocumentView, Task> load)
    {
        preview &= _mode == DocumentMode.Edit;
        if (await TabToOpenInAsync(preview) is not { } target)
        {
            return;
        }
        var (view, added) = target;
        if (_mode == DocumentMode.Edit)
        {
            view.IsPreview = preview;
        }
        if (preview)
        {
            // A workbench has one preview tab: an empty tab that took the document takes that part too.
            foreach (var other in _tabs.Where(t => t != view && t.IsPreview))
            {
                other.IsPreview = false;
            }
        }
        await load(view);
        if (view.IsBlank)
        {
            view.IsPreview = false;
            if (added && _tabs.Contains(view))
            {
                await CloseTabAsync(view);
            }
        }
    }

    /// <summary>
    /// The tab a document opens in, as <see cref="OpenInTabAsync"/> says, and whether it was added; or
    /// <see langword="null"/> when the document there may not leave, as when saving its changes failed.
    /// </summary>
    private async Task<(DocumentView View, bool Added)?> TabToOpenInAsync(bool preview)
    {
        if (_active.IsBlank)
        {
            return (_active, false);
        }
        DocumentView? replaced = null;
        if (_mode == DocumentMode.Read)
        {
            var document = _active.Document;
            replaced = document.Path is not null || document.GitHub is not null || document.Drive is not null || document.Address is not null ? _active : null;
        }
        else if (preview)
        {
            replaced = _tabs.FirstOrDefault(t => t.IsPreview);
        }
        if (replaced is null)
        {
            return (NewTab(), true);
        }
        if (!await replaced.LeaveAsync())
        {
            return null;
        }
        ShowTab(replaced);
        return (replaced, false);
    }
}
