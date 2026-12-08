using Avalonia.Controls;
using PolhemMd.GoogleDrive;
using PolhemMd.Localization;

namespace PolhemMd.Views;

/// <summary>Says why a request to Google Drive failed, with what the user can do about it.</summary>
internal static class DriveFailureDialog
{
    /// <summary>
    /// Shows the failure: a connection that stopped working offers the Connections page, where the user reconnects; an
    /// item that is gone says so in <paramref name="notFoundKey"/>'s words; anything else in Google's words.
    /// </summary>
    /// <param name="owner">The window the message shows over.</param>
    /// <param name="appSession">The app's session, which shows the Connections page.</param>
    /// <param name="ex">The failure.</param>
    /// <param name="titleKey">The key of the message's title, which says what failed.</param>
    /// <param name="notFoundKey">The key of what to say when the item is gone.</param>
    public static async Task ShowAsync(Window owner, AppSession appSession, DriveException ex, string titleKey, string notFoundKey = nameof(Strings.Drive_NotFoundMessage))
    {
        var title = Loc.T(titleKey);
        switch (ex.Failure)
        {
            case DriveFailure.ReconnectNeeded:
                // IMPORTANT: the browser is never opened from here; the user reconnects on the Connections page.
                if (await MessageDialog.ShowAsync(owner, title, Loc.T(nameof(Strings.Drive_ReconnectMessage)), Loc.T(nameof(Strings.Action_OpenSettings)), Loc.T(nameof(Strings.Action_Cancel))) == 0)
                {
                    appSession.ShowConnection(owner, ConnectionService.GoogleDrive);
                }
                break;

            case DriveFailure.NotFound:
                await MessageDialog.ShowAsync(owner, title, Loc.T(notFoundKey), Loc.T(nameof(Strings.Action_OK)));
                break;

            default:
                await MessageDialog.ShowAsync(owner, title, ex.Message, Loc.T(nameof(Strings.Action_OK)));
                break;
        }
    }
}
