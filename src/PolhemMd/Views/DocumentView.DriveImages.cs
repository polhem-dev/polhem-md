using PolhemMd.Documents;
using PolhemMd.Export;
using PolhemMd.GoogleDrive;
using PolhemMd.Localization;

namespace PolhemMd.Views;

/// <summary>Images pasted or dropped into a Google Drive file, uploaded at once to the images folder beside it.</summary>
internal sealed partial class DocumentView
{
    /// <summary>
    /// Uploads the images to the images folder beside the Drive file, made when the app finds none, each by a name no
    /// file the app may reach there has, and returns the names of those uploaded. A failure is said in a message; the
    /// images uploaded before it are still returned, to be linked.
    /// </summary>
    /// <remarks>
    /// With the <c>drive.file</c> scope an images folder the app did not make and the user did not pick cannot be seen,
    /// so the app makes another of the same name beside it (polhem-dev/polhem-md#159).
    /// </remarks>
    private async Task<List<string>?> UploadDriveImagesAsync(DriveFile file, IReadOnlyList<(string? Name, byte[] Data)> images)
    {
        if (file.Parent is not { } parent)
        {
            await MessageDialog.ShowAsync(_window, Loc.T(nameof(Strings.Image_AddFailed)), Loc.T(nameof(Strings.Drive_ImagesNoFolder)), Loc.T(nameof(Strings.Action_OK)));
            return null;
        }
        var client = _appSession.DriveClient;
        var names = new List<string>();
        try
        {
            using (ShowGitHubProgress(Loc.T(nameof(Strings.Drive_UploadingImages))))
            {
                var folder = (await client.ChildrenNamedAsync(parent, ImageNames.Folder, CancellationToken.None)).FirstOrDefault(i => i.IsFolder && i.Id is not null)?.Id
                    ?? (await client.CreateFolderAsync(ImageNames.Folder, parent, CancellationToken.None)).Id;
                var taken = new HashSet<string>(
                    (await client.ChildrenAsync(folder, CancellationToken.None)).Select(i => i.Name).OfType<string>(),
                    StringComparer.OrdinalIgnoreCase);
                foreach (var (own, data) in images)
                {
                    var name = ImageNames.Choose(own, ImageTime(), taken.Contains);
                    taken.Add(name);
                    await client.CreateFileAsync(folder, name, ImageMediaType.Of(data, null, name) ?? "application/octet-stream", data, CancellationToken.None);
                    names.Add(name);
                }
            }
        }
        catch (DriveException ex)
        {
            await DriveFailureDialog.ShowAsync(_window, _appSession, ex, nameof(Strings.Image_AddFailed), nameof(Strings.Drive_ImagesNoFolder));
        }
        return names;
    }
}
