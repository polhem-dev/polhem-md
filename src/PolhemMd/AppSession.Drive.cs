using Avalonia.Threading;
using PolhemMd.Localization;
using PolhemMd.Views;

namespace PolhemMd;

/// <summary>The app's connection to Google Drive, and the Drive documents open in its windows.</summary>
internal sealed partial class AppSession
{
    /// <summary>The texts of the Google Drive files open in any window with changes not yet uploaded, by Drive ID.</summary>
    public IReadOnlyDictionary<string, string> UnsavedDriveTexts()
    {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var view in AllDocuments())
        {
            if (view.Document.Drive is { } drive && view.Document.IsDirty)
            {
                texts[drive.File.Id] = view.Document.Text;
            }
        }
        return texts;
    }

    /// <summary>The tab that has the Google Drive file open, in any window.</summary>
    public DocumentView? FindDriveDocument(string fileId) =>
        AllDocuments().FirstOrDefault(v => v.Document.Drive?.File.Id == fileId);

    /// <summary>Shows the tab that has the Google Drive file open, in any window, and returns whether there is one.</summary>
    public bool ShowOpenDriveDocument(string fileId) => Show(FindDriveDocument(fileId));

    /// <summary>
    /// Disconnects Google Drive on this computer, and offers the Google Account page where the app's access can be taken
    /// back, which signs every computer out.
    /// </summary>
    /// <param name="owner">The window the message about it shows over.</param>
    public async Task DisconnectDriveAsync(Avalonia.Controls.Window owner)
    {
        await DriveSession.DisconnectAsync();
        var choice = await MessageDialog.ShowAsync(
            owner,
            Loc.T(nameof(Strings.Drive_DisconnectedTitle)),
            Loc.T(nameof(Strings.Drive_DisconnectedMessage)),
            Loc.T(nameof(Strings.Drive_OpenGoogleAccount)),
            Loc.T(nameof(Strings.Action_OK)));
        if (choice == 0)
        {
            await owner.Launcher.LaunchUriAsync(GoogleDrive.DriveApp.PermissionsPage);
        }
    }

    /// <summary>
    /// Tells the user once, the first time AI is used on a Google Drive document, that its content goes to the model
    /// they set up. The request is not held back; the message shows beside it.
    /// </summary>
    /// <param name="owner">The window the message shows over.</param>
    public void NoteAiOnDriveDocument(Avalonia.Controls.Window owner)
    {
        if (Settings.DriveAiNoticeShown)
        {
            return;
        }
        Settings.DriveAiNoticeShown = true;
        SaveSettings();
        Dispatcher.UIThread.Post(() => _ = MessageDialog.ShowAsync(
            owner,
            Loc.T(nameof(Strings.Drive_AiNoticeTitle)),
            Loc.T(nameof(Strings.Drive_AiNoticeMessage)),
            Loc.T(nameof(Strings.Action_OK))));
    }
}
