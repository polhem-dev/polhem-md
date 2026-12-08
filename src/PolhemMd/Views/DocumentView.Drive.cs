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
            if (draft is { } gone && failure!.Failure == DriveFailure.NotFound && !string.Equals(gone.Text, gone.Original.Text.Text, StringComparison.Ordinal))
            {
                // The file is gone, or out of reach: the changes not uploaded go to a backup the user is shown.
                if (TryDriveBackup(gone.Original.File, new DocumentText(gone.Text, gone.Original.Text.HasByteOrderMark)) is { } backupPath)
                {
                    DeleteDriveDraft(fileId);
                    await OfferBackupAsync(Loc.T(nameof(Strings.Drive_ReadFailed)), Loc.F(nameof(Strings.Drive_GoneMessage), gone.Original.File.Name), backupPath);
                    return failure.Failure;
                }
                // No backup could be written: the draft stays, and the file is said to be gone as below.
            }
            if (draft is { } kept && failure!.Failure != DriveFailure.NotFound)
            {
                // Offline, or the connection needs the user: the changes kept show, and are uploaded once it works.
                SetDocument(MarkdownDocument.FromDrive(kept.Original, kept.Text));
                _error = DriveErrorText(failure);
                ShowState();
                return null;
            }
            if (!quiet)
            {
                await ShowDriveFailureAsync(failure!, nameof(Strings.Drive_ReadFailed));
            }
            return failure!.Failure;
        }

        string? text = null;
        string? backup = null;
        if (draft is { } changes)
        {
            if (changes.Original.File.Revision == content.File.Revision)
            {
                text = changes.Text;
            }
            else if (string.Equals(changes.Text, changes.Original.Text.Text, StringComparison.Ordinal))
            {
                DeleteDriveDraft(fileId);
            }
            else if ((backup = TryDriveBackup(content.File, new DocumentText(changes.Text, changes.Original.Text.HasByteOrderMark))) is not null)
            {
                DeleteDriveDraft(fileId);
            }
            else
            {
                // The changes could not be put in a backup, so they are kept as they were and shown again.
                text = changes.Text;
                content = changes.Original;
            }
        }
        SetDocument(MarkdownDocument.FromDrive(content, text));
        if (_document.IsDirty)
        {
            ScheduleAutoSave();
        }
        if (backup is not null)
        {
            await OfferBackupAsync(Loc.T(nameof(Strings.Drive_ConflictTitle)), Loc.F(nameof(Strings.Drive_ConflictMessage), content.File.Name), backup);
        }
        return null;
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
        catch (DriveException ex)
        {
            if (document == _document)
            {
                _error = DriveErrorText(ex);
                ShowState();
                if (!quiet)
                {
                    await ShowDriveFailureAsync(ex, nameof(Strings.Drive_UploadFailed));
                }
            }
            return false;
        }
        if (document != _document)
        {
            // The tab shows another document now. Once uploaded, this one's draft goes; otherwise it is offered again
            // when the file is next opened.
            // The file may be open again elsewhere with a draft of its own, so only the draft of the text uploaded goes.
            if (result.Saved is not null && _appSession.DriveDrafts.Load(original.File.Id) is { } left && left.Text == text.Text)
            {
                DeleteDriveDraft(original.File.Id);
            }
            return result.Saved is not null;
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

        // The file changed on Drive since it was read: the user's text goes to a backup, and Drive's version takes its place.
        if (TryDriveBackup(original.File, new DocumentText(_document.Text, original.Text.HasByteOrderMark)) is not { } backup)
        {
            return false;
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
        return false;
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
                    _appSession.ShowSettings(_window, SettingsPage.Connections);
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
