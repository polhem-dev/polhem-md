using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using PolhemMd.Documents;
using PolhemMd.Localization;
using PolhemMd.Settings;

namespace PolhemMd.Views;

/// <summary>Opening documents into the window, by picker, sidebar, address or drop, and closing it.</summary>
internal sealed partial class DocumentWindow
{
    public async Task OpenAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Loc.T(nameof(Strings.Picker_Open)),
            AllowMultiple = true,
            FileTypeFilter = [DocumentView.MarkdownFiles, FilePickerFileTypes.All],
        });
        foreach (var path in OneInRead(files.Select(f => f.TryGetLocalPath()).OfType<string>()))
        {
            await _workspace.OpenFileAsync(path, this);
        }
    }

    public async Task OpenFolderAsync()
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = Loc.T(nameof(Strings.Picker_OpenFolder)) });
        if (folders is [var folder, ..] && folder.TryGetLocalPath() is { } path)
        {
            _sidebar.ShowFolder(path);
            ShowPanel(PanelFiles);
            _workspace.RememberFolder(path);
            _workspace.SaveSettings();
        }
    }

    /// <summary>Asks for a web address and opens the Markdown document there.</summary>
    public async Task OpenAddressAsync()
    {
        var clipboard = Clipboard is { } board ? await Avalonia.Input.Platform.ClipboardExtensions.TryGetTextAsync(board) : null;
        if (await UrlDialog.ShowAsync(this, clipboard) is { } address)
        {
            await _workspace.OpenAddressAsync(address, this);
        }
    }

    /// <summary>Opens a file New File created, with the caret in the editor ready to write.</summary>
    private async Task OpenNewFileAsync(string path)
    {
        await OpenFileHereAsync(path, inNewTab: false);
        if (_active.DocumentPath is { } current && Workspace.PathsEqual(current, path))
        {
            // A new file is made to write in, so the editor shows beside the preview when only the preview did.
            _active.ShowEditor();
            _active.FocusEditor();
        }
    }

    /// <summary>
    /// Opens a file clicked in the sidebar or linked from the document: in the tab shown, or in a new one when
    /// <paramref name="inNewTab"/> is set. A file open in any tab of any window is shown there instead.
    /// </summary>
    internal async Task OpenFileHereAsync(string path, bool inNewTab)
    {
        // Read has no tabs, so whatever is opened takes the place of the document shown.
        inNewTab &= _mode == DocumentMode.Edit;
        if (_active.DocumentPath is { } current && Workspace.PathsEqual(current, path))
        {
            return;
        }
        if (_workspace.ShowOpenDocument(path))
        {
            return;
        }
        // A document that has a file is saved before another takes its tab; a new one with text keeps its tab.
        if (inNewTab || (_active.DocumentPath is null && !_active.IsBlank))
        {
            await OpenInNewTabAsync(path);
            return;
        }
        if (_active.Document.IsDirty && !await _active.SaveAsync())
        {
            return;
        }
        await _active.LoadFileAsync(path);
    }

    /// <summary>Asks about the changes of every tab that has some, as closing each tab would, before the window closes.</summary>
    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_closeConfirmed)
        {
            return;
        }
        var asking = _tabs.Where(t => t.HasChangesToAskAbout()).ToList();
        if (asking.Count == 0)
        {
            return;
        }
        e.Cancel = true;
        foreach (var tab in asking)
        {
            ShowTab(tab);
            if (!await tab.ConfirmCloseAsync())
            {
                return;
            }
        }
        _closeConfirmed = true;
        Close();
    }

    /// <summary>Opens a web address or a Markdown file dropped on the window.</summary>
    private void AcceptDrops()
    {
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, (_, e) =>
        {
            e.DragEffects = DroppedAddress(e.DataTransfer) is not null || DroppedFiles(e.DataTransfer).Any() ? DragDropEffects.Copy : DragDropEffects.None;
        });
        AddHandler(DragDrop.DropEvent, (_, e) =>
        {
            if (OpenDropped(e.DataTransfer) is { } opening)
            {
                e.Handled = true;
                _ = opening;
            }
        });
    }

    /// <summary>
    /// Opens what was dropped: a web address, or else the Markdown files. Returns <see langword="null"/> when there is
    /// neither.
    /// </summary>
    internal Task? OpenDropped(IDataTransfer data)
    {
        if (DroppedAddress(data) is { } address)
        {
            return _workspace.OpenAddressAsync(address, this);
        }
        var files = OneInRead(DroppedFiles(data)).ToList();
        return files.Count == 0 ? null : Task.WhenAll(files.Select(path => _workspace.OpenFileAsync(path, this)));
    }

    /// <summary>The files to open of several: in Read, which shows one document at a time, only the first.</summary>
    private IEnumerable<string> OneInRead(IEnumerable<string> paths) => _mode == DocumentMode.Read ? paths.Take(1) : paths;

    private static Uri? DroppedAddress(IDataTransfer data) =>
        RemoteAddress.TryParse(data.TryGetText(), out var address) ? address : null;

    private static IEnumerable<string> DroppedFiles(IDataTransfer data) =>
        (data.TryGetFiles() ?? []).Select(f => f.TryGetLocalPath()).OfType<string>().Where(DocumentFile.IsMarkdownFile);
}
