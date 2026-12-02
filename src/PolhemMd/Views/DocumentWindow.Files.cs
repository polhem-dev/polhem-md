using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Polhem.Markdown;
using Polhem.Markdown.Avalonia;
using PolhemMd.Documents;
using PolhemMd.Localization;
using PolhemMd.Settings;

namespace PolhemMd.Views;

/// <summary>The document's file: opening, saving, auto save, and changes made on disk by other programs.</summary>
internal sealed partial class DocumentWindow
{
    public async Task LoadFileAsync(string path)
    {
        MarkdownDocument document;
        try
        {
            document = MarkdownDocument.Load(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await MessageDialog.ShowAsync(this, Loc.T(nameof(Strings.Dialog_CannotOpenTitle)), Loc.F(nameof(Strings.Dialog_CannotOpenMessage), Path.GetFileName(path), ex.Message), Loc.T(nameof(Strings.Action_OK)));
            return;
        }
        SetDocument(document);
    }

    public async Task OpenAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Loc.T(nameof(Strings.Picker_Open)),
            AllowMultiple = true,
            FileTypeFilter = [s_markdownFiles, FilePickerFileTypes.All],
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
            _showSidebar = true;
            ApplySidebar();
            _workspace.RememberFolder(path);
            _workspace.Settings.ShowSidebar = true;
            _workspace.SaveSettings();
        }
    }

    /// <summary>Saves to the document's file, or asks for one when it has none. Returns whether it was saved.</summary>
    public async Task<bool> SaveAsync()
    {
        // A GitHub file is not saved here; its changes go to GitHub.
        if (_document.GitHub is not null)
        {
            return await SubmitToGitHubAsync();
        }
        if (_document.Path is null)
        {
            return await SaveAsAsync();
        }
        return await TrySaveAsync(() => _document.Save());
    }

    public async Task<bool> SaveAsAsync()
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = Loc.T(nameof(Strings.Picker_SaveAs)),
            SuggestedFileName = _document.Path is null ? Loc.T(nameof(Strings.Document_Untitled)) + ".md" : Path.GetFileName(_document.Path),
            DefaultExtension = "md",
            FileTypeChoices = [s_markdownFiles],
            ShowOverwritePrompt = true,
        });
        if (file?.TryGetLocalPath() is not { } path)
        {
            return false;
        }
        if (_workspace.FindWindow(Path.GetFullPath(path)) is { } other && other != this)
        {
            await MessageDialog.ShowAsync(this, Loc.T(nameof(Strings.Dialog_FileOpenTitle)), Loc.F(nameof(Strings.Dialog_FileOpenMessage), Path.GetFileName(path)), Loc.T(nameof(Strings.Action_OK)));
            return false;
        }
        var gitHub = _document.GitHub?.File;
        if (!await TrySaveAsync(() => _document.SaveAs(path)))
        {
            return false;
        }
        if (gitHub is not null)
        {
            // The changes are in the file now, so the draft kept for GitHub is not needed.
            DeleteGitHubDraft(gitHub);
        }
        WatchFile();
        UpdateViewerBase();
        // A web document saved as a file is the user's own to change from now on.
        _editor.IsReadOnly = false;
        UpdateTitle();
        _chatPanel.OnDocumentSaved(_document.Path!);
        return true;
    }

    private void SetDocument(MarkdownDocument document)
    {
        _autoSave.Cancel();
        _review.Clear();
        _inline.Close();
        // The conversation belongs to the document, so a document that takes the window shows its own.
        _chatPanel.ShowDocument(document.Path);
        _document = document;
        _error = null;
        _imagesAllowed = false;
        _editor.IsReadOnly = document.IsReadOnly;
        _loadingText = true;
        _editor.Markdown = document.Text;
        _loadingText = false;
        _aiText.Reset(document.Text, document.Path is { } path ? _workspace.AiText.Load(path, document.Text) : []);
        // The viewer's options and image filter are set before its text, so the text's images are asked for under them.
        UpdateViewerBase();
        _viewer.Markdown = document.Text;
        _editor.CaretOffset = 0;
        _editor.ScrollToSourceOffset(0);
        ScrollPreviewToTop();
        WatchFile();
        _sidebar.Highlight(SidebarPath(document));
        _chatPanel.ShowReferences(OtherIncludedFiles());
        UpdateTitle();
        UpdateStatus();
        UpdateWelcome();
    }

    private void OnTextEdited()
    {
        if (_loadingText)
        {
            return;
        }
        _document.Text = _editor.Markdown ?? string.Empty;
        _aiText.OnTextChanged(_document.Text);
        ScheduleAutoSave();
        UpdateTitle();
        UpdateStatus();
        UpdateWelcome();
    }

    private bool CanAutoSave => _workspace.Settings.AutoSave && _document.Path is not null && !_document.IsMissingOnDisk;

    private void ScheduleAutoSave()
    {
        // A GitHub file's draft is kept whatever the auto save setting, and dropped once the changes are undone.
        if ((CanAutoSave && _document.IsDirty) || _document.GitHub is not null)
        {
            _autoSave.Trigger();
        }
    }

    private void FlushAutoSave()
    {
        if (_autoSave.IsPending || (CanAutoSave && _document.IsDirty))
        {
            _autoSave.Cancel();
            AutoSaveNow();
        }
    }

    private void AutoSaveNow()
    {
        if (_document.GitHub is not null)
        {
            KeepGitHubDraft();
            UpdateStatus();
            return;
        }
        if (!CanAutoSave || !_document.IsDirty)
        {
            return;
        }
        try
        {
            _document.Save();
            SaveAiText();
            _error = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _error = Loc.F(nameof(Strings.Status_AutoSaveFailed), ex.Message);
        }
        UpdateTitle();
        UpdateStatus();
    }

    private async Task<bool> TrySaveAsync(Action save)
    {
        _autoSave.Cancel();
        try
        {
            save();
            SaveAiText();
            _error = null;
            UpdateTitle();
            UpdateStatus();
            _sidebar.Highlight(SidebarPath(_document));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await MessageDialog.ShowAsync(this, Loc.T(nameof(Strings.Dialog_CannotSaveTitle)), ex.Message, Loc.T(nameof(Strings.Action_OK)));
            return false;
        }
    }

    /// <summary>Keeps which parts of the text just saved the AI wrote.</summary>
    private void SaveAiText()
    {
        if (_document.Path is not { } path)
        {
            return;
        }
        try
        {
            _workspace.AiText.Save(path, _document.Text, _aiText.Ranges);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The document itself was saved; only the AI text's color would be missing when it is opened again.
        }
    }

    private void WatchFile()
    {
        _fileWatcher?.Dispose();
        _fileWatcher = null;
        if (_document.Path is { } path && Directory.Exists(Path.GetDirectoryName(path)))
        {
            _fileWatcher = FileChangeWatcher.ForFile(path, () => Dispatcher.Post(() => _ = OnFileChangedOnDiskAsync()));
        }
    }

    private async Task OnFileChangedOnDiskAsync()
    {
        if (_askingAboutDiskChange)
        {
            return;
        }
        switch (_document.CheckDisk())
        {
            case DiskState.Missing:
                _autoSave.Cancel();
                UpdateStatus();
                break;

            case DiskState.Changed when !_document.IsDirty:
                _document.AcceptDiskChange();
                ShowReloadedText();
                break;

            case DiskState.Changed:
                _askingAboutDiskChange = true;
                _autoSave.Cancel();
                var choice = await MessageDialog.ShowAsync(
                    this,
                    Loc.T(nameof(Strings.Dialog_ChangedTitle)),
                    Loc.F(nameof(Strings.Dialog_ChangedMessage), _document.DisplayName),
                    Loc.T(nameof(Strings.Action_ReloadFromDisk)),
                    Loc.T(nameof(Strings.Action_KeepMine)));
                _askingAboutDiskChange = false;
                if (choice == 0)
                {
                    _document.AcceptDiskChange();
                    ShowReloadedText();
                }
                else
                {
                    _document.KeepOwnVersion();
                    ScheduleAutoSave();
                }
                break;

            default:
                UpdateStatus();
                break;
        }
        UpdateTitle();
    }

    private void ShowReloadedText()
    {
        var caret = _editor.CaretOffset;
        var top = _editor.FirstVisibleSourceOffset;
        _loadingText = true;
        _editor.Markdown = _document.Text;
        _loadingText = false;
        // Text another program wrote is not known to come from the AI.
        _aiText.Reset(_document.Text, []);
        _viewer.Markdown = _document.Text;
        _editor.CaretOffset = Math.Min(caret, _document.Text.Length);
        _editor.ScrollToSourceOffset(Math.Min(top, _document.Text.Length));
        UpdateStatus();
    }

    /// <summary>Opens a file New File created, with the caret in the editor ready to write.</summary>
    private async Task OpenNewFileAsync(string path)
    {
        await OpenFromSidebarAsync(path);
        if (_document.Path is { } current && Workspace.PathsEqual(current, path))
        {
            // A new file is made to write in, so the editor shows beside the preview when only the preview did.
            if (_viewMode == ViewMode.PreviewOnly)
            {
                SetViewMode(ViewMode.Split);
            }
            Dispatcher.UIThread.Post(() => _editor.Focus(), DispatcherPriority.Loaded);
        }
    }

    private async Task OpenFromSidebarAsync(string path)
    {
        if (_document.Path is { } current && Workspace.PathsEqual(current, path))
        {
            return;
        }
        if (_workspace.FindWindow(path) is { } open)
        {
            open.Activate();
            return;
        }
        // A document that has a file is saved before another takes the window; a new one with text keeps its window.
        if (_document.Path is null && !IsBlank)
        {
            await _workspace.OpenFileAsync(path, null);
            return;
        }
        if (_document.IsDirty && !await SaveAsync())
        {
            return;
        }
        await LoadFileAsync(path);
    }

    private void OnLinkActivated(object? sender, MarkdownLinkActivatedEventArgs e)
    {
        if (e.Uri is not { } uri)
        {
            return;
        }
        if (TryOpenLink(uri, out var opening))
        {
            e.Handled = true;
            _ = opening;
        }
        else if (uri.IsFile)
        {
            // WARNING: a local file other than a Markdown document is not handed to the system, which would run a
            // script or an app the link names in a document from someone else.
            e.Handled = true;
        }
    }

    /// <summary>
    /// Opens a link to a Markdown document in the app: a file on this computer, or one on the web, read as this one is.
    /// Returns <see langword="false"/> for any other link, which the browser opens.
    /// </summary>
    /// <param name="uri">The link.</param>
    /// <param name="opening">The opening of the document, when the link is to one.</param>
    internal bool TryOpenLink(Uri uri, out Task opening)
    {
        if (uri.IsFile)
        {
            if (LocalFile.TryGetPath(uri, out var path) && DocumentFile.IsMarkdownFile(path))
            {
                if (!CanReadBeside(path))
                {
                    opening = OpenOnceAllowedAsync(path, Path.GetDirectoryName(path)!);
                    return true;
                }
                if (File.Exists(path))
                {
                    opening = _workspace.OpenFileAsync(path, null);
                    return true;
                }
            }
        }
        else if (RemoteAddress.IsMarkdown(uri))
        {
            opening = _workspace.OpenAddressAsync(uri, this);
            return true;
        }
        opening = Task.CompletedTask;
        return false;
    }

    /// <summary>
    /// The <c>file</c> address of a folder, written out with its path escaped, so that a relative link resolves as a
    /// browser resolves it: <c>guide.md#part</c> names guide.md, and <c>My%20Guide.md</c> names My Guide.md.
    /// </summary>
    internal static Uri FolderAddress(string directory)
    {
        // A percent sign and, outside Windows, a backslash are characters of a folder's name, not an escape or a separator.
        var path = Path.GetFullPath(directory).Replace("%", "%25", StringComparison.Ordinal);
        if (!OperatingSystem.IsWindows())
        {
            path = path.Replace("\\", "%5C", StringComparison.Ordinal);
        }
        path = path.Replace(Path.DirectorySeparatorChar, '/');
        if (!path.EndsWith('/'))
        {
            path += "/";
        }
        return new UriBuilder { Scheme = Uri.UriSchemeFile, Host = string.Empty, Path = path }.Uri;
    }

    private void UpdateViewerBase()
    {
        var options = new MarkdownOptions();
        if (_document.Path is { } path && Path.GetDirectoryName(path) is { } directory)
        {
            options.BaseUri = FolderAddress(directory);
            options.AllowedImageSchemes.Add("file");
            // Links to the files beside the document resolve to file addresses, which the viewer shows as links only
            // when the scheme is allowed.
            options.AllowedLinkSchemes.Add("file");
        }
        else if (_document.Address is { } address)
        {
            options.BaseUri = address;
            // A document served over http has its own images over http too.
            options.AllowedImageSchemes.Add(address.Scheme);
        }
        _viewer.ImageRequestFilter = _document.Address is { } source
            ? image => AllowsImage(image, source)
            // A local image is read only from this computer, never from a share another computer offers, and only once its
            // folder may be read, which in the App Sandbox waits until the user allows it.
            : image => !image.IsFile || (LocalFile.TryGetPath(image, out var path) && CanReadBeside(path));
        _viewer.Options = options;
    }

    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_closeConfirmed)
        {
            return;
        }
        if (CanAutoSave && _document.IsDirty)
        {
            AutoSaveNow();
        }
        if (!_document.IsDirty)
        {
            return;
        }

        e.Cancel = true;
        if (_document.GitHub is not null)
        {
            await CloseGitHubFileAsync();
            return;
        }
        var choice = await MessageDialog.ShowAsync(
            this,
            Loc.T(nameof(Strings.Dialog_SaveChangesTitle)),
            Loc.F(nameof(Strings.Dialog_SaveChangesMessage), _document.DisplayName),
            Loc.T(nameof(Strings.Action_Save)),
            Loc.T(nameof(Strings.Action_DontSave)),
            Loc.T(nameof(Strings.Action_Cancel)));
        if (choice == 0 && !await SaveAsync())
        {
            return;
        }
        if (choice is 0 or 1)
        {
            _closeConfirmed = true;
            Close();
        }
    }

    /// <summary>Asks whether to submit the changes to the GitHub file before the window closes, or keep them for later.</summary>
    private async Task CloseGitHubFileAsync()
    {
        _autoSave.Cancel();
        KeepGitHubDraft();
        var choice = await MessageDialog.ShowAsync(
            this,
            Loc.T(nameof(Strings.GitHub_CloseTitle)),
            Loc.F(nameof(Strings.GitHub_CloseMessage), _document.DisplayName),
            Loc.T(nameof(Strings.GitHub_Submit)),
            Loc.T(nameof(Strings.GitHub_KeepDraft)),
            Loc.T(nameof(Strings.Action_Cancel)));
        if (choice == 0 && !await SubmitToGitHubAsync())
        {
            return;
        }
        if (choice is 0 or 1)
        {
            _closeConfirmed = true;
            Close();
        }
    }
}
