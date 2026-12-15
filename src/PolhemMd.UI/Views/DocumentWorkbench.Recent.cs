using PolhemMd.Documents;
using PolhemMd.GitHub;
using PolhemMd.GoogleDrive;
using PolhemMd.Localization;
using PolhemMd.Settings;

namespace PolhemMd.Views;

/// <summary>Opening a document of the recent list again, from File > Open Recent or the toolbar's More actions menu.</summary>
internal sealed partial class DocumentWorkbench
{
    /// <summary>
    /// Opens a document of the recent list in a tab of its own, or shows the tab that has it open. A Drive or GitHub file
    /// that is not found any more, or a file handed over without a path that cannot be reached, is said so and taken off
    /// the list.
    /// </summary>
    internal async Task OpenRecentDocumentAsync(RecentDocument recent)
    {
        if (recent.DriveFileId is { } fileId)
        {
            if (!_appSession.ShowOpenDriveDocument(fileId) && await OpenDriveFileAsync(fileId) == DriveFailure.NotFound)
            {
                _appSession.ForgetRecent(recent);
            }
        }
        else if (recent.GitHubFile is { } file)
        {
            if (!_appSession.ShowOpenDocument(file) && await OpenGitHubFileAsync(file) == GitHubFailure.NotFound)
            {
                _appSession.ForgetRecent(recent);
            }
        }
        else if (recent.StoredBookmark is { } bookmark)
        {
            await OpenRecentStoredFileAsync(recent, bookmark);
        }
        else if (recent.Address is { } address)
        {
            await _appSession.OpenAddressAsync(address, this);
        }
        else if (recent.Path is not null)
        {
            await _appSession.OpenFileAsync(_appSession.FindFile(recent), this);
        }
    }

    /// <summary>
    /// Opens a file handed over without a path again by its bookmark. The system cannot tell a file that is gone from one
    /// it cannot reach now, so either way it leaves the list and is picked again.
    /// </summary>
    private async Task OpenRecentStoredFileAsync(RecentDocument recent, string bookmark)
    {
        if (await StorageItemFile.OpenAsync(StorageProvider, bookmark, _appSession.PickedFilesWritable, recent.StoredName) is { } stored)
        {
            // Stays null when no tab took the file, as when the user kept the document of the tab shown.
            bool? read = null;
            await OpenInTabAsync(preview: false, async view => read = await view.LoadStoredAsync(stored));
            if (read == false)
            {
                // The view said why the file cannot be read.
                _appSession.ForgetRecent(recent);
            }
            return;
        }
        _appSession.ForgetRecent(recent);
        await this.ShowMessageAsync(
            Loc.T(nameof(Strings.Dialog_CannotOpenTitle)),
            Loc.F(nameof(Strings.Document_StoredGone), recent.StoredName ?? RecentDocumentList.FullName(recent)),
            Loc.T(nameof(Strings.Action_OK)));
    }
}
