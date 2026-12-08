using PolhemMd.Documents;
using PolhemMd.GoogleDrive;
using PolhemMd.Localization;

namespace PolhemMd.Views;

/// <summary>
/// Files on Google Drive: reading one to edit, keeping the changes not yet uploaded as a draft, uploading them when typing
/// pauses, and what happens when the file changed on Drive in the meantime.
/// </summary>
internal sealed partial class DocumentView
{
    /// <summary>
    /// How long typing pauses before a Drive file's changes are uploaded. Every upload adds a revision on Drive
    /// (polhem-dev/polhem-md#157), so this is much longer than a local file's auto save.
    /// </summary>
    internal static readonly TimeSpan DriveUploadDelay = TimeSpan.FromSeconds(30);

    private Task<bool>? _driveUpload;
    private bool _checkingDrive;

    /// <summary>Whether the changes are on their way to Drive.</summary>
    internal bool IsUploading => _driveUpload is { IsCompleted: false };

    /// <summary>
    /// Reads the Drive file and shows it to edit, with the changes kept from before. A file that cannot be read shows
    /// its draft when there is one, as offline; otherwise it is said so in a message, unless <paramref name="quiet"/> is set.
    /// </summary>
    /// <returns>Why the file could not be read, or <see langword="null"/> once it shows.</returns>
    internal async Task<DriveFailure?> OpenDriveFileAsync(string fileId, bool quiet = false)
    {
        DriveFileContent? content = null;
        DriveException? failure = null;
        try
        {
            using (ShowGitHubProgress(Loc.T(nameof(Strings.Drive_Loading))))
            {
                content = await _appSession.DriveClient.ReadAsync(fileId, CancellationToken.None);
            }
        }
        catch (DriveException ex)
        {
            failure = ex;
        }
        var draft = _appSession.DriveDrafts.Load(fileId);
        if (content is null)
        {
            return await ShowUnreadableAsync(fileId, failure!, draft, quiet);
        }

        var (shown, text, backup) = MergeDriveDraft(content, draft);
        SetDocument(MarkdownDocument.FromDrive(shown, text));
        if (_document.IsDirty)
        {
            ScheduleAutoSave();
        }
        if (backup is not null)
        {
            await OfferBackupAsync(Loc.T(nameof(Strings.Drive_ConflictTitle)), Loc.F(nameof(Strings.Drive_ConflictMessage), shown.File.Name), backup);
        }
        return null;
    }

    /// <summary>
    /// What a Drive file that could not be read shows: its draft, as offline, when Drive may have it still; a backup of
    /// the draft when Drive no longer has it; otherwise the failure in a message, unless <paramref name="quiet"/> is set.
    /// </summary>
    /// <returns>Why the file could not be read, or <see langword="null"/> when its draft shows.</returns>
    private async Task<DriveFailure?> ShowUnreadableAsync(string fileId, DriveException failure, (DriveFileContent Original, string Text)? draft, bool quiet)
    {
        if (draft is { } kept && failure.Failure != DriveFailure.NotFound)
        {
            // Offline, or the connection needs the user: the changes kept show, and are uploaded once it works.
            SetDocument(MarkdownDocument.FromDrive(kept.Original, kept.Text));
            _error = DriveErrorText(failure);
            ShowState();
            return null;
        }
        if (draft is { } gone && !string.Equals(gone.Text, gone.Original.Text.Text, StringComparison.Ordinal)
            && TryDriveBackup(gone.Original.File, new DocumentText(gone.Text, gone.Original.Text.HasByteOrderMark)) is { } backup)
        {
            // The file is gone, or out of reach: the changes not uploaded go to a backup the user is shown. When no
            // backup could be written, the draft stays and the file is said to be gone below.
            DeleteDriveDraft(fileId);
            await OfferBackupAsync(Loc.T(nameof(Strings.Drive_ReadFailed)), Loc.F(nameof(Strings.Drive_GoneMessage), gone.Original.File.Name), backup);
            return failure.Failure;
        }
        if (!quiet)
        {
            await ShowDriveFailureAsync(failure, nameof(Strings.Drive_ReadFailed));
        }
        return failure.Failure;
    }

    /// <summary>
    /// The file and text to show for a Drive file just read and the draft kept for it: the draft's text when the file is
    /// still at the draft's revision; otherwise Drive's text, with the draft's changes put in a backup.
    /// </summary>
    private (DriveFileContent Shown, string? Text, string? Backup) MergeDriveDraft(DriveFileContent content, (DriveFileContent Original, string Text)? draft)
    {
        if (draft is not { } changes)
        {
            return (content, null, null);
        }
        if (changes.Original.File.Revision == content.File.Revision)
        {
            return (content, changes.Text, null);
        }
        if (string.Equals(changes.Text, changes.Original.Text.Text, StringComparison.Ordinal))
        {
            DeleteDriveDraft(content.File.Id);
            return (content, null, null);
        }
        if (TryDriveBackup(content.File, new DocumentText(changes.Text, changes.Original.Text.HasByteOrderMark)) is { } backup)
        {
            DeleteDriveDraft(content.File.Id);
            return (content, null, backup);
        }
        // The changes could not be put in a backup, so they are kept as they were and shown again.
        return (changes.Original, changes.Text, null);
    }

    /// <summary>
    /// Uploads the changes to the Drive file when it has not changed on Drive since it was read. When it has, the
    /// changes go to a backup and Drive's version takes their place, and the user is told where the backup is. A
    /// failure leaves the changes in the draft and in the status bar; with <paramref name="quiet"/> unset it is also said
    /// in a message. Returns whether the changes reached Drive.
    /// </summary>
    internal async Task<bool> UploadToDriveAsync(bool quiet)
    {
        // One upload at a time; a second waits for the first, and then uploads what is left.
        while (_driveUpload is { IsCompleted: false } running)
        {
            await running;
        }
        if (_document.Drive is null)
        {
            return false;
        }
        var upload = UploadOnceAsync(quiet);
        _driveUpload = upload;
        return await upload;
    }

    private async Task<bool> UploadOnceAsync(bool quiet)
    {
        _driveUploadTimer.Cancel();
        KeepDriveDraft();
        var document = _document;
        if (document.Drive is not { } original || !document.IsDirty)
        {
            return true;
        }
        var text = new DocumentText(document.Text, original.Text.HasByteOrderMark);
        DriveSaveResult result;
        try
        {
            result = await _appSession.DriveClient.SaveAsync(original, text, CancellationToken.None);
        }
        catch (DriveException ex) when (document == _document)
        {
            _error = DriveErrorText(ex);
            ShowState();
            if (!quiet)
            {
                await ShowDriveFailureAsync(ex, nameof(Strings.Drive_UploadFailed));
            }
            return false;
        }
        catch (DriveException)
        {
            // The tab shows another document now; the draft is offered again when the file is next opened.
            return false;
        }
        if (document != _document)
        {
            return UploadedAfterLeaving(original.File.Id, text, result);
        }
        if (result.Saved is { } saved)
        {
            _document.TakeDrive(saved);
            _error = null;
            // Text typed while the upload was on its way is kept as a draft, and goes with the next upload.
            KeepDriveDraft();
            if (_document.IsDirty)
            {
                ScheduleAutoSave();
            }
            _appSession.UpdateRecentTitle(_document);
            ShowState();
            return true;
        }

        await ResolveDriveConflictAsync(document, original);
        return false;
    }

    /// <summary>
    /// Ends an upload that finished after the tab moved on to another document: once uploaded, the draft of the text
    /// uploaded goes. The file may be open again elsewhere with a draft of its own, which stays.
    /// </summary>
    private bool UploadedAfterLeaving(string fileId, DocumentText text, DriveSaveResult result)
    {
        if (result.Saved is null)
        {
            return false;
        }
        if (_appSession.DriveDrafts.Load(fileId) is { } left && left.Text == text.Text)
        {
            DeleteDriveDraft(fileId);
        }
        return true;
    }

    /// <summary>
    /// Puts the user's text in a backup after the file changed on Drive since it was read, and shows Drive's version in
    /// its place, telling the user where the backup is.
    /// </summary>
    private async Task ResolveDriveConflictAsync(MarkdownDocument document, DriveFileContent original)
    {
        if (TryDriveBackup(original.File, new DocumentText(document.Text, original.Text.HasByteOrderMark)) is not { } backup)
        {
            return;
        }
        DeleteDriveDraft(original.File.Id);
        try
        {
            var content = await _appSession.DriveClient.ReadAsync(original.File.Id, CancellationToken.None);
            if (document == _document)
            {
                SetDocument(MarkdownDocument.FromDrive(content));
            }
        }
        catch (DriveException ex) when (document == _document)
        {
            // The backup holds the changes; the tab keeps showing them until Drive's version can be read.
            _document.TakeDrive(original with { Text = new DocumentText(_document.Text, original.Text.HasByteOrderMark) });
            _error = DriveErrorText(ex);
        }
        catch (DriveException)
        {
            // The tab shows another document now; the backup holds the changes, and the user is told where below.
        }
        if (document == _document)
        {
            ShowState();
        }
        await OfferBackupAsync(Loc.T(nameof(Strings.Drive_ConflictTitle)), Loc.F(nameof(Strings.Drive_ConflictMessage), original.File.Name), backup);
    }

    /// <summary>
    /// Uploads the changes as the file leaves its tab or window. Returns whether it may leave: when the changes could
    /// be neither uploaded nor kept in the draft, the user is asked first.
    /// </summary>
    internal async Task<bool> UploadBeforeLeavingAsync()
    {
        if (await UploadToDriveAsync(quiet: true) || _document.Drive is not { } original || !_document.IsDirty)
        {
            return true;
        }
        if (_appSession.DriveDrafts.Load(original.File.Id) is { } draft && draft.Text == _document.Text)
        {
            return true;
        }
        return await MessageDialog.ShowAsync(
            _window,
            Loc.T(nameof(Strings.Drive_UploadFailed)),
            Loc.F(nameof(Strings.Drive_NotKeptMessage), original.File.Name),
            Loc.T(nameof(Strings.Action_Discard)),
            Loc.T(nameof(Strings.Action_Cancel))) == 0;
    }

    /// <summary>
    /// Reads the Drive file's revision once, as when the window gets the focus back or the tab is shown, and takes
    /// Drive's version when the file changed there and has no changes here. Changes here are checked when they upload.
    /// </summary>
    internal async Task CheckDriveFileAsync()
    {
        if (_document.Drive is not { } shown || _checkingDrive || IsUploading)
        {
            return;
        }
        if (_document.IsDirty)
        {
            // A change that could not be uploaded before, as while offline, is tried again.
            ScheduleDriveUpload();
            return;
        }
        _checkingDrive = true;
        var document = _document;
        try
        {
            var file = await _appSession.DriveClient.FileAsync(shown.File.Id, CancellationToken.None);
            if (file.Revision == shown.File.Revision)
            {
                return;
            }
            var content = await _appSession.DriveClient.ReadAsync(shown.File.Id, CancellationToken.None);
            if (document == _document && !_document.IsDirty && !IsUploading)
            {
                _document.ReloadDrive(content);
                ShowReloadedText();
                ShowState();
            }
        }
        catch (DriveException)
        {
            // Offline, or the connection needs the user: the next check tries again, and an upload says what is wrong.
        }
        finally
        {
            _checkingDrive = false;
        }
    }

    /// <summary>Starts the wait before the changes upload, when the settings auto save.</summary>
    private void ScheduleDriveUpload()
    {
        if (_appSession.Settings.AutoSave && _document.Drive is not null && _document.IsDirty)
        {
            _driveUploadTimer.Trigger();
        }
    }

    /// <summary>Keeps the changes not yet uploaded, or drops the draft once there are none.</summary>
    private void KeepDriveDraft()
    {
        if (_document.Drive is not { } original)
        {
            return;
        }
        try
        {
            if (_document.IsDirty)
            {
                _appSession.DriveDrafts.Save(original, _document.Text);
            }
            else
            {
                _appSession.DriveDrafts.Delete(original.File.Id);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _error = Loc.F(nameof(Strings.Drive_DraftFailed), ex.Message);
        }
    }

    private void DeleteDriveDraft(string fileId)
    {
        try
        {
            _appSession.DriveDrafts.Delete(fileId);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A draft left behind is offered again, as a backup, when the file is next opened.
        }
    }

    private string? TryDriveBackup(DriveFile file, DocumentText text)
    {
        try
        {
            return _appSession.DriveDrafts.Backup(file, text, DateTimeOffset.Now);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _error = Loc.F(nameof(Strings.Drive_DraftFailed), ex.Message);
            ShowState();
            return null;
        }
    }

    /// <summary>What the status bar says when the changes could not reach Drive; they stay on this computer either way.</summary>
    private static string DriveErrorText(DriveException ex) => ex.Failure == DriveFailure.ReconnectNeeded
        ? Loc.T(nameof(Strings.Drive_StatusReconnect))
        : Loc.F(nameof(Strings.Drive_StatusOffline), ex.Message);

    private async Task ShowDriveFailureAsync(DriveException ex, string titleKey)
    {
        var title = Loc.T(titleKey);
        switch (ex.Failure)
        {
            case DriveFailure.ReconnectNeeded:
                // IMPORTANT: the browser is never opened from here; the user reconnects on the Connections page.
                if (await MessageDialog.ShowAsync(_window, title, Loc.T(nameof(Strings.Drive_ReconnectMessage)), Loc.T(nameof(Strings.Action_OpenSettings)), Loc.T(nameof(Strings.Action_Cancel))) == 0)
                {
                    _appSession.ShowConnection(_window, ConnectionService.GoogleDrive);
                }
                break;

            case DriveFailure.NotFound:
                await MessageDialog.ShowAsync(_window, title, Loc.T(nameof(Strings.Drive_NotFoundMessage)), Loc.T(nameof(Strings.Action_OK)));
                break;

            default:
                await MessageDialog.ShowAsync(_window, title, ex.Message, Loc.T(nameof(Strings.Action_OK)));
                break;
        }
    }
}
