using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using PolhemMd.Documents;
using PolhemMd.GitHub;
using PolhemMd.Localization;
using PolhemMd.Settings;

namespace PolhemMd.Views;

/// <summary>Opening documents into the workbench, by picker, sidebar, address or drop.</summary>
internal sealed partial class DocumentWorkbench
{
    public async Task OpenAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Loc.T(nameof(Strings.Picker_Open)),
            AllowMultiple = true,
            FileTypeFilter = [DocumentView.MarkdownFiles, FilePickerFileTypes.All],
        });
        await OpenPickedAsync(files);
    }

    /// <summary>
    /// Opens files the picker handed over: those with a path as a file of this computer, the others, as a browser hands
    /// them, each in a tab of its own.
    /// </summary>
    internal async Task OpenPickedAsync(IReadOnlyList<IStorageFile> files)
    {
        var paths = new List<string>();
        foreach (var file in files)
        {
            if (await _appSession.PathOfPickedAsync(file) is { } path)
            {
                paths.Add(path);
            }
            else
            {
                await OpenStoredFileAsync(await StorageItemFile.CreateAsync(file, _appSession.PickedFilesWritable));
            }
        }
        foreach (var path in OneInRead(paths))
        {
            await _appSession.OpenFileAsync(path, this);
        }
    }

    /// <summary>Opens a file the system handed over without a path, as a browser does, in a tab of its own.</summary>
    internal Task OpenStoredFileAsync(IStoredFile file) => OpenInTabAsync(preview: false, view => view.LoadStoredAsync(file));

    /// <summary>
    /// Asks for a folder and opens it as the workspace: by its path on this computer, or, as a browser hands one over
    /// without a path, through the system (polhem-dev/polhem-md#336). Where the system cannot pick a folder, as Safari and
    /// Firefox cannot, that is said instead.
    /// </summary>
    public async Task OpenFolderAsync()
    {
        if (!StorageProvider.CanPickFolder)
        {
            await this.ShowMessageAsync(Loc.T(nameof(Strings.Dialog_CannotOpenFolderTitle)), Loc.T(nameof(Strings.Dialog_CannotPickFolder)), Loc.T(nameof(Strings.Action_OK)));
            return;
        }
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = Loc.T(nameof(Strings.Picker_OpenFolder)) });
        if (folders is [var folder, ..])
        {
            await OpenPickedFolderAsync(folder);
        }
    }

    /// <summary>Opens a picked or dropped folder as the workspace, by its path or else through the system.</summary>
    private async Task OpenPickedFolderAsync(IStorageFolder folder)
    {
        if (folder.TryGetLocalPath() is { } path)
        {
            await OpenFolderWorkspaceAsync(path);
        }
        else
        {
            await ListStoredFolderAsync(await Folders.StorageItemFolder.CreateAsync(folder, _appSession.PickedFilesWritable));
        }
    }

    /// <summary>Asks for a web address and opens the Markdown document there.</summary>
    public async Task OpenAddressAsync()
    {
        // A browser asks the user before a page reads the clipboard, which would hold up the question for an address
        // that is rarely there; the field takes a paste instead.
        var clipboard = !OperatingSystem.IsBrowser() && Clipboard is { } board ? await Avalonia.Input.Platform.ClipboardExtensions.TryGetTextAsync(board) : null;
        if (await this.AskAddressAsync(clipboard) is { } address)
        {
            await _appSession.OpenAddressAsync(address, this);
        }
    }

    /// <summary>Opens a file New File created, in a tab of its own with the caret in the editor ready to write.</summary>
    private async Task OpenNewFileAsync(string path)
    {
        await OpenFileHereAsync(path, preview: false);
        if (_active.DocumentPath is { } current && FilePaths.AreEqual(current, path))
        {
            // A new file is made to write in, so the editor shows beside the preview when only the preview did.
            _active.ShowEditor();
            _active.FocusEditor();
        }
    }

    /// <summary>
    /// Opens a file clicked in the sidebar or linked from the document: in the preview tab when
    /// <paramref name="preview"/> is set, as a plain click does, and else in a tab of its own, as a click with the command
    /// key or a double click does. A file open in any tab of any window is shown there instead, and kept when it is not
    /// opened as a preview.
    /// </summary>
    public async Task OpenFileHereAsync(string path, bool preview)
    {
        if (_appSession.FindDocument(path) is { } open)
        {
            if (!preview)
            {
                open.IsPreview = false;
            }
            _appSession.ShowOpenDocument(path);
            return;
        }
        await OpenInTabAsync(preview, view => view.LoadFileAsync(path));
    }

    /// <summary>Opens a web address, a Markdown file or a folder dropped on the workbench.</summary>
    private void AcceptDrops()
    {
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, (_, e) =>
        {
            e.DragEffects = DroppedAddress(e.DataTransfer) is not null || DroppedFiles(e.DataTransfer).Any() || DroppedFolder(e.DataTransfer) is not null
                ? DragDropEffects.Copy
                : DragDropEffects.None;
        });
        AddHandler(DragDrop.DropEvent, (_, e) =>
        {
            // The task opening what was dropped runs on; only whether there was anything to open matters here.
            e.Handled = OpenDropped(e.DataTransfer) is not null;
        });
    }

    /// <summary>
    /// Opens what was dropped: the address of a GitHub repository's page as the workspace, another web address as a
    /// document, or else the Markdown files, or else a folder as the workspace. Returns <see langword="null"/> when there
    /// is none of them.
    /// </summary>
    internal Task? OpenDropped(IDataTransfer data)
    {
        if (DroppedAddress(data) is { } address)
        {
            return GitHubRepository.TryParse(address, out var repository)
                ? ListRepositoryAsync(repository, _appSession.LastBranch(repository))
                : _appSession.OpenAddressAsync(address, this);
        }
        var files = OneInRead(DroppedFiles(data)).ToList();
        if (files.Count > 0)
        {
            return Task.WhenAll(files.Select(path => _appSession.OpenFileAsync(path, this)));
        }
        return DroppedFolder(data) is { } folder ? OpenPickedFolderAsync(folder) : null;
    }

    /// <summary>The files to open of several: in Read, which shows one document at a time, only the first.</summary>
    private IEnumerable<string> OneInRead(IEnumerable<string> paths) => _mode == DocumentMode.Read ? paths.Take(1) : paths;

    private static Uri? DroppedAddress(IDataTransfer data) =>
        RemoteAddress.TryParse(data.TryGetText(), out var address) ? address : null;

    /// <summary>
    /// The first folder dropped, if any: one on this computer that is there, or one handed over without a path, as a
    /// browser hands one over.
    /// </summary>
    private static IStorageFolder? DroppedFolder(IDataTransfer data) =>
        (data.TryGetFiles() ?? []).OfType<IStorageFolder>().FirstOrDefault(f => f.TryGetLocalPath() is not { } path || Directory.Exists(path));

    private static IEnumerable<string> DroppedFiles(IDataTransfer data) =>
        (data.TryGetFiles() ?? []).Select(f => f.TryGetLocalPath()).OfType<string>().Where(DocumentFile.IsMarkdownFile);
}
