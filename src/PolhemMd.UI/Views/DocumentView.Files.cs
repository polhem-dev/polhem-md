using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Polhem.Markdown;
using Polhem.Markdown.Avalonia;
using PolhemMd.Documents;
using PolhemMd.GoogleDrive;
using PolhemMd.Localization;

namespace PolhemMd.Views;

/// <summary>The document's file: opening, saving, auto save, and changes made on disk by other programs.</summary>
internal sealed partial class DocumentView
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
            await _window.ShowMessageAsync( Loc.T(nameof(Strings.Dialog_CannotOpenTitle)), Loc.F(nameof(Strings.Dialog_CannotOpenMessage), Path.GetFileName(path), ex.Message), Loc.T(nameof(Strings.Action_OK)));
            return;
        }
        SetDocument(document);
    }

    /// <summary>Reads a file the system's picker handed over without a path. Returns whether it was read.</summary>
    public async Task<bool> LoadStoredAsync(IStoredFile file)
    {
        MarkdownDocument document;
        try
        {
            document = await MarkdownDocument.LoadStoredAsync(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await _window.ShowMessageAsync(Loc.T(nameof(Strings.Dialog_CannotOpenTitle)), Loc.F(nameof(Strings.Dialog_CannotOpenMessage), file.Name, ex.Message), Loc.T(nameof(Strings.Action_OK)));
            return false;
        }
        SetDocument(document);
        return true;
    }

    /// <summary>Saves to the document's file, or asks for one when it has none. Returns whether it was saved.</summary>
    public async Task<bool> SaveAsync()
    {
        // A GitHub file is not saved here; its changes go to GitHub.
        if (_document.GitHub is not null)
        {
            return await SubmitToGitHubAsync();
        }
        // A Drive file is not saved here either; its changes are uploaded.
        if (_document.Drive is not null)
        {
            return await UploadToDriveAsync(quiet: false);
        }
        if (_document.Stored is { CanWrite: true })
        {
            return await WriteStoredAsync(quiet: false);
        }
        if (_document.Path is null)
        {
            return await SaveAsAsync();
        }
        return await TrySaveAsync(() => _document.Save());
    }

    public async Task<bool> SaveAsAsync()
    {
        var suggested = _document.Path is null && _document.Stored is null ? Loc.T(nameof(Strings.Document_Untitled)) + ".md" : _document.DisplayName;
        if (!await ExplainDownloadSaveAsync(suggested))
        {
            return false;
        }
        var file = await _window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = Loc.T(nameof(Strings.Picker_SaveAs)),
            SuggestedFileName = suggested,
            DefaultExtension = "md",
            FileTypeChoices = [MarkdownFiles],
            ShowOverwritePrompt = true,
        });
        if (file is null)
        {
            return false;
        }
        if (await _appSession.PathOfPickedAsync(file) is { } path)
        {
            return await SaveAsAsync(path);
        }
        return await SaveAsStoredAsync(await StorageItemFile.CreateAsync(file, _appSession.PickedFilesWritable));
    }

    /// <summary>
    /// Says, the first time, that saving downloads a copy where the browser cannot write files, and asks whether to go on
    /// (polhem-dev/polhem-md#312). Returns whether to save; elsewhere, and after the first time, it always does.
    /// </summary>
    private async Task<bool> ExplainDownloadSaveAsync(string fileName)
    {
        if (_appSession.PickedFilesWritable || _appSession.Settings.ExplainedDownloadSave)
        {
            return true;
        }
        if (!await _window.ShowAsync(DownloadSaveDialog.Create(fileName, opened: _document.Stored is not null)))
        {
            return false;
        }
        _appSession.Settings.ExplainedDownloadSave = true;
        _appSession.SaveSettings();
        return true;
    }

    /// <summary>Saves the document as a file the system's picker handed over without a path, which the user chose.</summary>
    internal async Task<bool> SaveAsStoredAsync(IStoredFile file)
    {
        var gitHub = _document.GitHub?.File;
        var drive = _document.Drive?.File;
        _autoSave.Cancel();
        try
        {
            await _document.SaveAsStoredAsync(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await _window.ShowMessageAsync(Loc.T(nameof(Strings.Dialog_CannotSaveTitle)), ex.Message, Loc.T(nameof(Strings.Action_OK)));
            return false;
        }
        if (gitHub is not null)
        {
            DeleteGitHubDraft(gitHub);
        }
        if (drive is not null)
        {
            _driveUploadTimer.Cancel();
            DeleteDriveDraft(drive.Id);
        }
        _error = null;
        WatchFile();
        UpdateViewerBase();
        _editor.IsReadOnly = false;
        ShowState();
        _appSession.RememberRecent(_document, onDefaultBranch: false);
        return true;
    }

    // One write to a file handed over without a path at a time: an auto save and a save the user asked for may meet.
    private readonly SemaphoreSlim _storedWrite = new(1, 1);

    /// <summary>
    /// Writes the text to the file handed over without a path. A save the user asked for says why it failed; an auto save
    /// shows it in the status. Returns whether it was written.
    /// </summary>
    private async Task<bool> WriteStoredAsync(bool quiet)
    {
        if (!quiet)
        {
            _autoSave.Cancel();
        }
        string? failure = null;
        await _storedWrite.WaitAsync();
        try
        {
            if (_document.Stored is null || (quiet && !_document.IsDirty))
            {
                return true;
            }
            await _document.SaveStoredAsync();
            _appSession.UpdateRecentTitle(_document);
            _error = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            failure = ex.Message;
        }
        finally
        {
            _storedWrite.Release();
        }
        if (failure is not null)
        {
            if (quiet)
            {
                _error = Loc.F(nameof(Strings.Status_AutoSaveFailed), failure);
            }
            else
            {
                await _window.ShowMessageAsync(Loc.T(nameof(Strings.Dialog_CannotSaveTitle)), failure, Loc.T(nameof(Strings.Action_OK)));
            }
        }
        ShowState();
        return failure is null;
    }

    /// <summary>Saves the document as the file at <paramref name="path"/>, which the user chose.</summary>
    internal async Task<bool> SaveAsAsync(string path)
    {
        if (_appSession.FindDocument(Path.GetFullPath(path)) is { } other && other != this)
        {
            await _window.ShowMessageAsync( Loc.T(nameof(Strings.Dialog_FileOpenTitle)), Loc.F(nameof(Strings.Dialog_FileOpenMessage), Path.GetFileName(path)), Loc.T(nameof(Strings.Action_OK)));
            return false;
        }
        var gitHub = _document.GitHub?.File;
        var drive = _document.Drive?.File;
        var pendingImages = _document.PendingImages.ToList();
        if (!await TrySaveAsync(() => _document.SaveAs(path)))
        {
            return false;
        }
        if (gitHub is not null)
        {
            // The changes are in the file now, its images beside it, so the draft kept for GitHub is not needed.
            WritePendingImagesBeside(pendingImages, _document.Path!);
            DeleteGitHubDraft(gitHub);
        }
        if (drive is not null)
        {
            // The changes are in a file on this computer now, which is the user's to upload again if they want.
            _driveUploadTimer.Cancel();
            DeleteDriveDraft(drive.Id);
        }
        WatchFile();
        UpdateViewerBase();
        // A web document saved as a file is the user's own to change from now on.
        _editor.IsReadOnly = false;
        ShowState();
        _window.OnDocumentSaved(this, _document.Path!);
        return true;
    }

    private void SetDocument(MarkdownDocument document)
    {
        _autoSave.Cancel();
        _driveUploadTimer.Cancel();
        _review.Clear();
        _inline.Close();
        RememberLeaving(document);
        _window.OnDocumentReplacing(this, document.Path);
        _document = document;
        _error = null;
        _imagesAllowed = false;
        _editor.IsReadOnly = document.IsReadOnly;
        _loadingText = true;
        _editor.Markdown = document.Text;
        _loadingText = false;
        _aiText.Reset(document.Text, document.Path is { } path ? _appSession.AiText.Load(path, document.Text) : []);
        // The viewer's options and image filter are set before its text, so the text's images are asked for under them.
        UpdateViewerBase();
        _viewer.Markdown = document.Text;
        _editor.CaretOffset = 0;
        _editor.ScrollToSourceOffset(0);
        ScrollPreviewToTop();
        WatchFile();
        _window.OnDocumentShown(this);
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
        // A document the user changed is one they are working on, which another click must not take the place of.
        _isPreview = false;
        ShowState();
        UpdateWelcome();
    }

    /// <summary>Whether saving the document downloads a new file, as a browser without the File System Access API does.</summary>
    internal bool SavesByDownload => _document.Stored is { CanWrite: false };

    internal bool CanAutoSave =>
        _appSession.Settings.AutoSave && ((_document.Path is not null && !_document.IsMissingOnDisk) || _document.Stored is { CanWrite: true });

    /// <summary>
    /// Whether closing the app now would lose changes: ones auto-save has not written yet, or ones nothing writes or
    /// keeps, as in a new document, a file saved by download, or with auto-save off. A GitHub or Google Drive file keeps
    /// its changes as a draft, and so does a document whose text the session keeps.
    /// </summary>
    internal bool WouldLoseChanges =>
        _document.IsDirty && (_autoSave.IsPending || !(CanAutoSave || KeepsUnsavedText || _document.GitHub is not null || _document.Drive is not null));

    private void ScheduleAutoSave()
    {
        // A GitHub or Drive file's draft is kept whatever the auto save setting, and dropped once the changes are undone.
        if ((CanAutoSave && _document.IsDirty) || KeepsUnsavedText || _document.GitHub is not null || _document.Drive is not null)
        {
            _autoSave.Trigger();
        }
        ScheduleDriveUpload();
    }

    /// <summary>Writes at once what auto save was about to, as when the window loses the focus.</summary>
    internal void FlushAutoSave()
    {
        if (_autoSave.IsPending || (CanAutoSave && _document.IsDirty))
        {
            _autoSave.Cancel();
            AutoSaveNow();
        }
        if (_document.Drive is not null && _document.IsDirty && _appSession.Settings.AutoSave)
        {
            // Losing the focus or switching tabs uploads at once what was waiting for typing to pause.
            _ = UploadToDriveAsync(quiet: true);
        }
    }

    private void AutoSaveNow()
    {
        KeepUnsavedText();
        if (_document.GitHub is not null)
        {
            KeepGitHubDraft();
            ShowState();
            return;
        }
        if (_document.Drive is not null)
        {
            KeepDriveDraft();
            ShowState();
            return;
        }
        if (!CanAutoSave || !_document.IsDirty)
        {
            return;
        }
        if (_document.Stored is not null)
        {
            _ = WriteStoredAsync(quiet: true);
            return;
        }
        try
        {
            _document.Save();
            SaveAiText();
            _appSession.UpdateRecentTitle(_document);
            _error = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _error = Loc.F(nameof(Strings.Status_AutoSaveFailed), ex.Message);
        }
        ShowState();
    }

    private async Task<bool> TrySaveAsync(Action save)
    {
        _autoSave.Cancel();
        try
        {
            save();
            SaveAiText();
            _appSession.UpdateRecentTitle(_document);
            _error = null;
            ShowState();
            HighlightInSidebar();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await _window.ShowMessageAsync( Loc.T(nameof(Strings.Dialog_CannotSaveTitle)), ex.Message, Loc.T(nameof(Strings.Action_OK)));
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
            _appSession.AiText.Save(path, _document.Text, _aiText.Ranges);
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
                break;

            case DiskState.Changed when !_document.IsDirty:
                _document.AcceptDiskChange();
                ShowReloadedText();
                break;

            case DiskState.Changed:
                _askingAboutDiskChange = true;
                _autoSave.Cancel();
                var choice = await _window.ShowMessageAsync(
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
        }
        ShowState();
    }

    private void ShowReloadedText()
    {
        _appSession.UpdateRecentTitle(_document);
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
                    opening = OpenOnceAllowedAsync(path, Path.GetDirectoryName(path)!, preview: !_linkInNewTab);
                    return true;
                }
                if (File.Exists(path))
                {
                    opening = _window.OpenFileHereAsync(path, preview: !_linkInNewTab);
                    return true;
                }
            }
        }
        else if (RemoteAddress.IsMarkdown(uri))
        {
            opening = _appSession.OpenAddressAsync(uri, _window, preview: !_linkInNewTab);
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
        _viewer.ImageRequestFilter = ImageFilter();
        UpdatePreviewImageLoader();
        _viewer.Options = CreateViewerOptions();
    }

    /// <summary>
    /// The preview's options for the document: whether its front matter shows, as the settings say, and the base its links
    /// and images resolve against, and their schemes.
    /// </summary>
    private MarkdownOptions CreateViewerOptions()
    {
        var options = new MarkdownOptions { ShowFrontMatter = _appSession.Settings.ShowFrontMatter };
        if (_document.Path is { } path && Path.GetDirectoryName(path) is { } directory)
        {
            options.BaseUri = FolderAddress(directory);
            options.AllowedImageSchemes.Add("file");
            // Links to the files beside the document resolve to file addresses, which the viewer shows as links only
            // when the scheme is allowed.
            options.AllowedLinkSchemes.Add("file");
        }
        else if (_document.Drive?.File.Parent is { } folder)
        {
            // Images beside a Drive file are read from Drive, as the app may reach them.
            options.BaseUri = DriveImageReader.FolderAddress(folder);
            options.AllowedImageSchemes.Add(DriveImageReader.Scheme);
        }
        else if (_document.Address is { } address)
        {
            options.BaseUri = address;
            // A document served over http has its own images over http too.
            options.AllowedImageSchemes.Add(address.Scheme);
        }
        return options;
    }

    /// <summary>Whether the preview loads the image at an address, as things stand now.</summary>
    /// <remarks>
    /// Where a workflow badge is read from another site (<see cref="AppSessionBase.ReadsImagesAsWebPage"/>), that site
    /// has to be allowed as well, so the badge is held back with the other sites' images.
    /// </remarks>
    private Func<Uri, bool> ImageFilter()
    {
        Func<Uri, bool> allows = _document.Address is { } source
            ? image => AllowsImage(image, source)
            // A local image is read only from this computer, never from a share another computer offers, and only once its
            // folder may be read, which in the App Sandbox waits until the user allows it.
            : image => !image.IsFile || (LocalFile.TryGetPath(image, out var path) && CanReadBeside(path));
        return _appSession.ReadsImagesAsWebPage
            ? image => allows(image) && (WorkflowBadge.ReadableAddress(image) is not { } badge || allows(badge))
            : allows;
    }

    /// <summary>
    /// Writes what auto save may, and returns whether changes are left that closing has to ask about.
    /// </summary>
    internal bool HasChangesToAskAbout()
    {
        if (CanAutoSave && _document.IsDirty)
        {
            AutoSaveNow();
        }
        return _document.IsDirty;
    }

    /// <summary>
    /// Asks what to do with the changes before the document closes: save them, or submit a GitHub file's, or let them
    /// go. Returns whether the document may close.
    /// </summary>
    internal async Task<bool> ConfirmCloseAsync()
    {
        if (_document.GitHub is not null)
        {
            return await ConfirmCloseGitHubFileAsync();
        }
        if (_document.Drive is not null)
        {
            // Closing uploads the changes. When that fails they stay in the draft, which comes back with the file.
            return await UploadBeforeLeavingAsync();
        }
        if (_document.Stored is not null && CanAutoSave)
        {
            // An auto save writes through the system and may still be on its way: closing waits for it instead of asking.
            return await WriteStoredAsync(quiet: false);
        }
        var choice = await _window.ShowMessageAsync(
            Loc.T(nameof(Strings.Dialog_SaveChangesTitle)),
            Loc.F(nameof(Strings.Dialog_SaveChangesMessage), _document.DisplayName),
            Loc.T(nameof(Strings.Action_Save)),
            Loc.T(nameof(Strings.Action_DontSave)),
            Loc.T(nameof(Strings.Action_Cancel)));
        if (choice == 0 && !await SaveAsync())
        {
            return false;
        }
        return choice is 0 or 1;
    }

    /// <summary>Asks whether to submit the changes to the GitHub file before it closes, or keep them for later.</summary>
    private async Task<bool> ConfirmCloseGitHubFileAsync()
    {
        _autoSave.Cancel();
        KeepGitHubDraft();
        var choice = await _window.ShowMessageAsync(
            Loc.T(nameof(Strings.GitHub_CloseTitle)),
            Loc.F(nameof(Strings.GitHub_CloseMessage), _document.DisplayName),
            Loc.T(nameof(Strings.GitHub_Submit)),
            Loc.T(nameof(Strings.GitHub_KeepDraft)),
            Loc.T(nameof(Strings.Action_Cancel)));
        if (choice == 0 && !await SubmitToGitHubAsync())
        {
            return false;
        }
        return choice is 0 or 1;
    }
}
