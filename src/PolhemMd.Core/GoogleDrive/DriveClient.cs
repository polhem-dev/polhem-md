using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using PolhemMd.Documents;

namespace PolhemMd.GoogleDrive;

/// <summary>
/// The calls the app makes to the Drive API v3 as the connected account: reading a file, uploading its text when it has
/// not changed on Drive since it was read, and who the account is.
/// </summary>
/// <remarks>
/// Drive ignores <c>If-Match</c> on an upload (polhem-dev/polhem-md#157), so a save reads the file's head revision first
/// and uploads only when it is still the one the text was read at. A change made elsewhere in the moment between the
/// two is not caught; Drive keeps it as an earlier revision.
/// </remarks>
internal sealed partial class DriveClient(HttpClient http, IDriveSession session)
{
    /// <summary>How long a request may take.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private const string MetadataFields = "id,name,mimeType,headRevisionId,md5Checksum,size,trashed,parents";

    /// <summary>The file as it is on Drive now, without its text.</summary>
    /// <exception cref="DriveException">The file is gone, or Drive could not be asked.</exception>
    public async Task<DriveFile> FileAsync(string fileId, CancellationToken cancellationToken)
    {
        var metadata = await SendAsync(
            () => new HttpRequestMessage(HttpMethod.Get, FileUri(fileId, $"fields={MetadataFields}&supportsAllDrives=true")),
            DriveJsonContext.Default.DriveFileMetadata,
            cancellationToken);
        return ToFile(metadata, fileId);
    }

    /// <summary>
    /// Reads the file's text, with the revision it is at. The revision is read before and after the text, and the read
    /// is made once more when the two differ. When they differ again, the text is given with the earlier revision, so
    /// the next upload finds the file changed and keeps the user's text in a backup rather than writing over the change.
    /// </summary>
    /// <exception cref="DriveException">The file is gone, too large, or Drive could not be asked.</exception>
    public async Task<DriveFileContent> ReadAsync(string fileId, CancellationToken cancellationToken)
    {
        var before = await FileAsync(fileId, cancellationToken);
        var (bytes, after) = await DownloadAsync(before, cancellationToken);
        if (after.Revision != before.Revision)
        {
            before = after;
            (bytes, after) = await DownloadAsync(before, cancellationToken);
        }
        return new DriveFileContent(after.Revision == before.Revision ? after : before, DocumentFile.Decode(bytes));
    }

    /// <summary>The file's content, and the file as it is once the content was read.</summary>
    private async Task<(byte[] Bytes, DriveFile After)> DownloadAsync(DriveFile file, CancellationToken cancellationToken)
    {
        if (file.Size > RemoteDocumentLoader.MaxBytes)
        {
            throw TooLarge();
        }
        var bytes = await SendAsync(
            () => new HttpRequestMessage(HttpMethod.Get, FileUri(file.Id, "alt=media&supportsAllDrives=true")),
            RemoteDocumentLoader.MaxBytes,
            cancellationToken);
        return (bytes, await FileAsync(file.Id, cancellationToken));
    }

    private static DriveException TooLarge() =>
        new(DriveFailure.Other, Localization.Loc.T(nameof(Localization.Strings.Remote_TooLarge)));

    /// <summary>
    /// Uploads <paramref name="text"/> as the file's new content when the file is still at the revision
    /// <paramref name="original"/> was read at; otherwise uploads nothing and reports the conflict.
    /// </summary>
    /// <exception cref="DriveException">The file is gone, or Drive could not be asked.</exception>
    public async Task<DriveSaveResult> SaveAsync(DriveFileContent original, DocumentText text, CancellationToken cancellationToken)
    {
        var now = await FileAsync(original.File.Id, cancellationToken);
        if (now.Revision != original.File.Revision)
        {
            return new DriveSaveResult(null);
        }
        var bytes = DocumentFile.Encode(text);
        var metadata = await SendAsync(
            () =>
            {
                var content = new ByteArrayContent(bytes);
                content.Headers.ContentType = new MediaTypeHeaderValue(DriveApp.MarkdownMimeType);
                return new HttpRequestMessage(HttpMethod.Patch, new Uri(DriveApp.UploadApi, $"files/{Uri.EscapeDataString(original.File.Id)}?uploadType=media&fields={MetadataFields}&supportsAllDrives=true"))
                {
                    Content = content,
                };
            },
            DriveJsonContext.Default.DriveFileMetadata,
            cancellationToken);
        return new DriveSaveResult(new DriveFileContent(ToFile(metadata, original.File.Id), text));
    }

    /// <summary>The connected account's email address, or <see langword="null"/> when Drive did not give it.</summary>
    /// <exception cref="DriveException">Drive could not be asked.</exception>
    public async Task<string?> AccountAsync(CancellationToken cancellationToken)
    {
        var about = await SendAsync(
            () => new HttpRequestMessage(HttpMethod.Get, new Uri(DriveApp.Api, "about?fields=user(emailAddress,displayName)")),
            DriveJsonContext.Default.DriveAbout,
            cancellationToken);
        return about.User?.EmailAddress ?? about.User?.DisplayName;
    }

    private static Uri FileUri(string fileId, string query) => new(DriveApp.Api, $"files/{Uri.EscapeDataString(fileId)}?{query}");

    internal static DriveFile ToFile(DriveFileMetadata metadata, string fileId)
    {
        if (metadata.Trashed)
        {
            throw new DriveException(DriveFailure.NotFound, "The file is in the trash.");
        }
        if (metadata.Revision is not { } revision || metadata.Name is not { } name)
        {
            // A Google Docs file, or another kind with no content of its own, has neither.
            throw new DriveException(DriveFailure.NotFound, "The file has no content the app can read.");
        }
        return new DriveFile(metadata.Id ?? fileId, name, revision) { Size = metadata.Size, Parent = metadata.Parents?.FirstOrDefault() };
    }

    private async Task<T> SendAsync<T>(Func<HttpRequestMessage> request, JsonTypeInfo<T> type, CancellationToken cancellationToken)
    {
        var body = await SendAsync(request, RemoteDocumentLoader.MaxBytes, cancellationToken);
        try
        {
            return JsonSerializer.Deserialize(body, type) ?? throw new DriveException(DriveFailure.Other, "Drive gave an empty answer.");
        }
        catch (JsonException ex)
        {
            throw new DriveException(DriveFailure.Other, "Drive gave an answer the app cannot read.", ex);
        }
    }

    /// <summary>
    /// Sends the request with the access token and returns the answer's body. A refused token is refreshed and the
    /// request sent once more; refused again, the connection stopped working.
    /// </summary>
    private async Task<byte[]> SendAsync(Func<HttpRequestMessage> request, long maxBytes, CancellationToken cancellationToken)
    {
        var (token, status, body) = await SendWithTokenAsync(request, null, maxBytes, cancellationToken);
        if (status == HttpStatusCode.Unauthorized)
        {
            (_, status, body) = await SendWithTokenAsync(request, token, maxBytes, cancellationToken);
        }
        return status switch
        {
            _ when (int)status is >= 200 and < 300 => body,
            HttpStatusCode.Unauthorized => throw new DriveException(DriveFailure.ReconnectNeeded, ErrorMessage(body, "Drive refused the connection.")),
            HttpStatusCode.NotFound => throw new DriveException(DriveFailure.NotFound, ErrorMessage(body, "The file was not found.")),
            _ => throw new DriveException(DriveFailure.Other, ErrorMessage(body, $"Drive answered {(int)status}.")),
        };
    }

    /// <summary>Sends the request with a token, a new one when Drive just refused <paramref name="refused"/>.</summary>
    private async Task<(string Token, HttpStatusCode Status, byte[] Body)> SendWithTokenAsync(
        Func<HttpRequestMessage> request, string? refused, long maxBytes, CancellationToken cancellationToken)
    {
        var token = await session.AccessTokenAsync(cancellationToken, refused);
        using var message = request();
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var (status, body) = await SendOnceAsync(message, maxBytes, cancellationToken);
        return (token, status, body);
    }

    private async Task<(HttpStatusCode Status, byte[] Body)> SendOnceAsync(HttpRequestMessage message, long maxBytes, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        try
        {
            using var response = await http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            return (response.StatusCode, await ReadBoundedAsync(response.Content, maxBytes, timeout.Token));
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new DriveException(DriveFailure.Other, "Google Drive did not answer in time.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new DriveException(DriveFailure.Other, ex.Message, ex);
        }
        catch (IOException ex)
        {
            // The connection broke while the answer was read, which .NET gives as an `HttpIOException`.
            throw new DriveException(DriveFailure.Other, ex.Message, ex);
        }
    }

    /// <summary>Reads an answer's body, stopping once it is larger than <paramref name="maxBytes"/>.</summary>
    private static async Task<byte[]> ReadBoundedAsync(HttpContent content, long maxBytes, CancellationToken cancellationToken)
    {
        if (content.Headers.ContentLength > maxBytes)
        {
            throw TooLarge();
        }
        await using var stream = await content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > maxBytes)
            {
                throw TooLarge();
            }
            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }
        return buffer.ToArray();
    }

    private static string ErrorMessage(byte[] body, string fallback)
    {
        try
        {
            return body.Length > 0 && JsonSerializer.Deserialize(body, DriveJsonContext.Default.DriveErrorResponse)?.Error?.Message is { Length: > 0 } message
                ? message
                : fallback;
        }
        catch (JsonException)
        {
            return fallback;
        }
    }
}
