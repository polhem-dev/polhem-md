using PolhemMd.GoogleDrive;
using PolhemMd.Localization;

namespace PolhemMd.Views;

/// <summary>Opening Google Drive files into the workbench: with Google's picker, or again from File > Open Recent.</summary>
internal sealed partial class DocumentWorkbench
{
    /// <summary>
    /// Shows Google's file picker in the browser, which also connects Google Drive when it is not connected yet, and
    /// opens the Markdown files picked, each in a tab of its own; in Read only the first, in place of the document shown.
    /// </summary>
    public async Task OpenDriveFilesAsync()
    {
        // Cancelled, or not picked in time, nothing is tried again; a failure was said.
        if (await PickFromDriveAsync(DrivePick.Files, nameof(Strings.MenuItem_OpenDriveFile)) is not { Status: DriveAuthorizationStatus.Authorized } authorization)
        {
            return;
        }
        var picked = _mode == Settings.DocumentMode.Read ? authorization.PickedFileIds.Take(1) : authorization.PickedFileIds;
        foreach (var fileId in picked.Where(id => !_appSession.ShowOpenDriveDocument(id)))
        {
            await OpenDriveFileAsync(fileId);
        }
    }

    /// <summary>
    /// Opens a Drive file the app may already reach, as File > Open Recent does, in a tab of its own; in Read in place of
    /// the document shown. Opens no browser: a connection that stopped working is said so, with the way to reconnect.
    /// </summary>
    /// <returns>Why the file could not be read, or <see langword="null"/> once it shows.</returns>
    internal async Task<DriveFailure?> OpenDriveFileAsync(string fileId)
    {
        DriveFailure? failure = null;
        await OpenInTabAsync(preview: false, async view => failure = await view.OpenDriveFileAsync(fileId));
        return failure;
    }
}
