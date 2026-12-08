using Polhem.Markdown;
using PolhemMd.Export;

namespace PolhemMd.GoogleDrive;

/// <summary>
/// Reads the images a Google Drive file shows by a relative path, such as <c>images/chart.png</c>: the preview resolves
/// the path against <see cref="FolderAddress"/> of the file's folder, and the reader finds each folder and the image by
/// name on Drive.
/// </summary>
/// <remarks>
/// With the <c>drive.file</c> scope the app reads only images it uploaded or the user picked (polhem-dev/polhem-md#157);
/// any other shows its alternative text, as an image that is not there does. A path above the file's folder is not
/// followed.
/// </remarks>
internal sealed class DriveImageReader(DriveClient client)
{
    /// <summary>The scheme of the addresses that stand for a Drive folder; nothing outside the app reads them.</summary>
    public const string Scheme = "polhem-drive";

    private const string Host = "folder";

    /// <summary>The address a Drive file's relative paths resolve against: its folder, by ID.</summary>
    public static Uri FolderAddress(string folderId) => new($"{Scheme}://{Host}/{Uri.EscapeDataString(folderId)}/");

    /// <summary>Whether the address is one <see cref="FolderAddress"/> resolves to.</summary>
    public static bool IsDriveAddress(Uri address) =>
        address.IsAbsoluteUri
            && string.Equals(address.Scheme, Scheme, StringComparison.OrdinalIgnoreCase)
            && string.Equals(address.Host, Host, StringComparison.OrdinalIgnoreCase);

    /// <summary>The image at the address, or <see langword="null"/> when the app cannot reach it or it is not an image.</summary>
    public async Task<MarkdownImageContent?> ReadAsync(Uri source, CancellationToken cancellationToken)
    {
        if (!IsDriveAddress(source))
        {
            return null;
        }
        var segments = source.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.UnescapeDataString).ToArray();
        if (segments.Length < 2)
        {
            return null;
        }
        try
        {
            var folder = segments[0];
            foreach (var name in segments[1..^1])
            {
                var found = (await client.ChildrenNamedAsync(folder, name, cancellationToken)).FirstOrDefault(i => i.IsFolder && i.Id is not null);
                if (found is null)
                {
                    return null;
                }
                folder = found.Id!;
            }
            var file = (await client.ChildrenNamedAsync(folder, segments[^1], cancellationToken)).FirstOrDefault(i => !i.IsFolder && i.Id is not null);
            if (file is null)
            {
                return null;
            }
            var bytes = await client.DownloadAsync(file.Id!, DriveClient.MaxImageBytes, cancellationToken);
            return ImageMediaType.Of(bytes, file.MimeType, file.Name) is { } mediaType ? new MarkdownImageContent(mediaType, bytes) : null;
        }
        catch (DriveException)
        {
            // Offline, or the connection needs the user: the image shows its alternative text.
            return null;
        }
    }
}
