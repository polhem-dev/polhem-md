using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using PolhemMd.Documents;
using PolhemMd.Localization;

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
        foreach (var file in files)
        {
            if (file.TryGetLocalPath() is { } path)
            {
                await _workspace.OpenFileAsync(path, this);
            }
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
        await OpenFromSidebarAsync(path);
        if (_view.DocumentPath is { } current && Workspace.PathsEqual(current, path))
        {
            // A new file is made to write in, so the editor shows beside the preview when only the preview did.
            _view.ShowEditor();
            _view.FocusEditor();
        }
    }

    private async Task OpenFromSidebarAsync(string path)
    {
        if (_view.DocumentPath is { } current && Workspace.PathsEqual(current, path))
        {
            return;
        }
        if (_workspace.FindWindow(path) is { } open)
        {
            open.Activate();
            return;
        }
        // A document that has a file is saved before another takes the window; a new one with text keeps its window.
        if (_view.DocumentPath is null && !_view.IsBlank)
        {
            await _workspace.OpenFileAsync(path, null);
            return;
        }
        if (_view.Document.IsDirty && !await _view.SaveAsync())
        {
            return;
        }
        await _view.LoadFileAsync(path);
    }

    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_closeConfirmed || !_view.HasChangesToAskAbout())
        {
            return;
        }
        e.Cancel = true;
        if (await _view.ConfirmCloseAsync())
        {
            _closeConfirmed = true;
            Close();
        }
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
        var files = DroppedFiles(data).ToList();
        return files.Count == 0 ? null : Task.WhenAll(files.Select(path => _workspace.OpenFileAsync(path, this)));
    }

    private static Uri? DroppedAddress(IDataTransfer data) =>
        RemoteAddress.TryParse(data.TryGetText(), out var address) ? address : null;

    private static IEnumerable<string> DroppedFiles(IDataTransfer data) =>
        (data.TryGetFiles() ?? []).Select(f => f.TryGetLocalPath()).OfType<string>().Where(DocumentFile.IsMarkdownFile);
}
