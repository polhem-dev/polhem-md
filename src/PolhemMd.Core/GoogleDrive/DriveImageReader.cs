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
/// any other shows its alternative text, as an image that is not there does. <see cref="ReadAsync"/> returns nothing for
/// an address outside the folder the reader was made for, such as a path above it.
/// </remarks>
/// <param name="client">The client to read Drive with.</param>
/// <param name="folderId">The folder of the file whose images are read.</param>
internal sealed class DriveImageReader(DriveClient client, string folderId)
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
        if (segments.Length < 2 || segments[0] != folderId)
        {
            return null;
        }
        try
        {
            return await FindAsync(segments[0], segments.AsMemory(1), cancellationToken) is { } file
                && await client.DownloadAsync(file.Id!, DriveClient.MaxImageBytes, cancellationToken) is var bytes
                && ImageMediaType.Of(bytes, file.MimeType, file.Name) is { } mediaType
                    ? new MarkdownImageContent(mediaType, bytes)
                    : null;
        }
        catch (DriveException)
        {
            // Offline, or the connection needs the user: the image shows its alternative text.
            return null;
        }
    }

    // Drive allows several items of one name in a folder, as when the user picks an images folder after the app made
    // another beside it, so each folder of the name is looked in until the file is found.
    private async Task<DriveFileMetadata?> FindAsync(string folder, ReadOnlyMemory<string> path, CancellationToken cancellationToken)
    {
        var name = path.Span[0];
        var found = await client.ChildrenNamedAsync(folder, name, cancellationToken);
        if (path.Length == 1)
        {
            return found.Find(i => !i.IsFolder && i.Id is not null);
        }
        foreach (var child in found.Where(i => i.IsFolder && i.Id is not null))
        {
            if (await FindAsync(child.Id!, path[1..], cancellationToken) is { } file)
            {
                return file;
            }
        }
        return null;
    }
}
