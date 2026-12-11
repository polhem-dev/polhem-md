using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace PolhemMd.GoogleDrive;

/// <summary>
/// The calls a Drive folder open as a workspace needs: the folder itself, what is in it, and the files and folders the
/// app creates in it.
/// </summary>
/// <remarks>
/// With the <c>drive.file</c> scope Drive lists only the items the app created or the user picked
/// (polhem-dev/polhem-md#157): a folder's other files and subfolders are left out of every listing, as if absent.
/// </remarks>
internal sealed partial class DriveClient
{
    /// <summary>The largest image the app reads from Drive, as large as the preview shows from elsewhere.</summary>
    public const long MaxImageBytes = Export.ExportImages.MaxBytes;

    private const string FolderFields = "id,name,mimeType,trashed,parents";

    /// <summary>The folder, as it is on Drive now.</summary>
    /// <exception cref="DriveException">The folder is gone, is not a folder, or Drive could not be asked.</exception>
    public async Task<DriveFolder> FolderAsync(string folderId, CancellationToken cancellationToken)
    {
        var metadata = await SendAsync(
            () => new HttpRequestMessage(HttpMethod.Get, FileUri(folderId, $"fields={FolderFields}&supportsAllDrives=true")),
            DriveJsonContext.Default.DriveFileMetadata,
            cancellationToken);
        if (metadata.Trashed || !metadata.IsFolder || metadata.Name is not { } name)
        {
            throw new DriveException(DriveFailure.NotFound, "The folder is in the trash, or is not a folder.");
        }
        return new DriveFolder(metadata.Id ?? folderId, name) { Parent = metadata.Parents?.FirstOrDefault() };
    }

    /// <summary>The files and folders in the folder that the app may reach, not in the trash, page by page.</summary>
    /// <exception cref="DriveException">Drive could not be asked.</exception>
    public Task<List<DriveFileMetadata>> ChildrenAsync(string folderId, CancellationToken cancellationToken) =>
        ListAsync($"'{Quote(folderId)}' in parents and trashed = false", cancellationToken);

    /// <summary>
    /// The items in the folder named <paramref name="name"/> that the app may reach, the earliest made first, so the same
    /// one comes first each time; Drive allows several.
    /// </summary>
    /// <exception cref="DriveException">Drive could not be asked.</exception>
    public Task<List<DriveFileMetadata>> ChildrenNamedAsync(string folderId, string name, CancellationToken cancellationToken) =>
        ListAsync($"'{Quote(folderId)}' in parents and name = '{Quote(name)}' and trashed = false", cancellationToken, "createdTime");

    /// <summary>Creates a folder in <paramref name="parentId"/>, or at the root of My Drive.</summary>
    /// <exception cref="DriveException">The parent is gone or out of reach, or Drive could not be asked.</exception>
    public async Task<DriveFolder> CreateFolderAsync(string name, string? parentId, CancellationToken cancellationToken)
    {
        var item = new DriveNewItem { Name = name, MimeType = DriveApp.FolderMimeType, Parents = [parentId ?? DriveApp.RootFolderId] };
        var metadata = await SendAsync(
            () => new HttpRequestMessage(HttpMethod.Post, new Uri(DriveApp.Api, $"files?fields={FolderFields}&supportsAllDrives=true"))
            {
                Content = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(item, DriveJsonContext.Default.DriveNewItem))
                {
                    Headers = { ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "UTF-8" } },
                },
            },
            DriveJsonContext.Default.DriveFileMetadata,
            cancellationToken);
        return new DriveFolder(metadata.Id ?? throw new DriveException(DriveFailure.Other, "Drive did not give the new folder's ID."), metadata.Name ?? name)
        {
            Parent = metadata.Parents?.FirstOrDefault() ?? parentId,
        };
    }

    /// <summary>
    /// Creates a file in the folder with <paramref name="content"/> as its content, as one upload of its metadata and
    /// content. Drive allows two files of the same name, so the caller checks the name first.
    /// </summary>
    /// <exception cref="DriveException">The folder is gone or out of reach, or Drive could not be asked.</exception>
    public async Task<DriveFile> CreateFileAsync(string folderId, string name, string mimeType, byte[] content, CancellationToken cancellationToken)
    {
        var item = new DriveNewItem { Name = name, MimeType = mimeType, Parents = [folderId] };
        var metadata = await SendAsync(
            () =>
            {
                var body = new MultipartContent("related");
                var json = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(item, DriveJsonContext.Default.DriveNewItem));
                json.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "UTF-8" };
                body.Add(json);
                var media = new ByteArrayContent(content);
                media.Headers.ContentType = new MediaTypeHeaderValue(mimeType);
                body.Add(media);
                return new HttpRequestMessage(HttpMethod.Post, new Uri(DriveApp.UploadApi, $"files?uploadType=multipart&fields={MetadataFields}&supportsAllDrives=true"))
                {
                    Content = body,
                };
            },
            DriveJsonContext.Default.DriveFileMetadata,
            cancellationToken);
        return ToFile(metadata, metadata.Id ?? string.Empty) with { Parent = metadata.Parents?.FirstOrDefault() ?? folderId };
    }

    /// <summary>The file's content, up to <paramref name="maxBytes"/>.</summary>
    /// <exception cref="DriveException">The file is gone, larger, or Drive could not be asked.</exception>
    public Task<byte[]> DownloadAsync(string fileId, long maxBytes, CancellationToken cancellationToken) =>
        SendAsync(
            () => new HttpRequestMessage(HttpMethod.Get, FileUri(fileId, "alt=media&supportsAllDrives=true")),
            maxBytes,
            cancellationToken);

    private async Task<List<DriveFileMetadata>> ListAsync(string query, CancellationToken cancellationToken, string? orderBy = null)
    {
        var items = new List<DriveFileMetadata>();
        string? page = null;
        do
        {
            var address = new StringBuilder("files?q=").Append(Uri.EscapeDataString(query))
                .Append("&fields=").Append(Uri.EscapeDataString($"nextPageToken,files({MetadataFields})"))
                .Append("&pageSize=1000&supportsAllDrives=true&includeItemsFromAllDrives=true");
            if (orderBy is not null)
            {
                address.Append("&orderBy=").Append(Uri.EscapeDataString(orderBy));
            }
            if (page is not null)
            {
                address.Append("&pageToken=").Append(Uri.EscapeDataString(page));
            }
            var uri = new Uri(DriveApp.Api, address.ToString());
            var list = await SendAsync(() => new HttpRequestMessage(HttpMethod.Get, uri), DriveJsonContext.Default.DriveFileList, cancellationToken);
            items.AddRange(list.Files ?? []);
            page = list.NextPageToken is { Length: > 0 } next ? next : null;
        }
        while (page is not null);
        return items;
    }

    /// <summary>A value as a string in Drive's query language, which escapes a quote and a backslash with a backslash.</summary>
    internal static string Quote(string value) => value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("'", "\\'", StringComparison.Ordinal);
}
