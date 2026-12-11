using System.Net.Http.Headers;
using Polhem.Markdown;
using PolhemMd.Documents;

namespace PolhemMd.Export;

/// <summary>
/// Reads an image for an exported page: a file on this computer, or one on the web. Whether the image may be read at
/// all is the caller's to decide first, by the rules the preview loads images under.
/// </summary>
internal static class ExportImages
{
    /// <summary>The largest image written into a page, in bytes; a larger one stays a link.</summary>
    public const int MaxBytes = 20 * 1024 * 1024;

    /// <summary>How long an image on the web may take to arrive, its redirects included.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    private static readonly ProductInfoHeaderValue s_userAgent =
        new("PolhemMD", typeof(ExportImages).Assembly.GetName().Version?.ToString(3) ?? "0");

    /// <summary>
    /// Reads the image at <paramref name="source"/>. Returns <see langword="null"/> when it cannot be had or is not an
    /// image: a missing file, a server error, a timeout, more than <see cref="MaxBytes"/>, or bytes of another kind.
    /// </summary>
    /// <param name="source">The image's address: a <c>file</c> address on this computer, or an <c>http</c> or <c>https</c> one.</param>
    /// <param name="http">The client that reads images on the web.</param>
    /// <param name="cancellationToken">Ends the read.</param>
    public static async Task<MarkdownImageContent?> ReadAsync(Uri source, HttpClient http, CancellationToken cancellationToken)
    {
        if (source.IsFile)
        {
            return LocalFile.TryGetPath(source, out var path) ? await ReadFileAsync(path, cancellationToken) : null;
        }
        if (source.Scheme == Uri.UriSchemeHttps || source.Scheme == Uri.UriSchemeHttp)
        {
            return await DownloadAsync(source, http, cancellationToken);
        }
        return null;
    }

    private static async Task<MarkdownImageContent?> ReadFileAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length > MaxBytes)
            {
                return null;
            }
            var bytes = await File.ReadAllBytesAsync(path, cancellationToken);
            return Content(bytes, declared: null, path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The preview shows such an image as missing too; the page leaves it out.
            return null;
        }
    }

    private static async Task<MarkdownImageContent?> DownloadAsync(Uri source, HttpClient http, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, source);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("image/*"));
            // Many sites refuse a request that does not say which program sends it.
            request.Headers.UserAgent.Add(s_userAgent);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > MaxBytes)
            {
                return null;
            }
            var bytes = await ReadLimitedAsync(await response.Content.ReadAsStreamAsync(timeout.Token), timeout.Token);
            return bytes is null ? null : Content(bytes, response.Content.Headers.ContentType?.MediaType, source.AbsolutePath);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Timed out: the page keeps the image as a link, as it would have been without the export.
            return null;
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }

    internal static async Task<byte[]?> ReadLimitedAsync(Stream stream, CancellationToken cancellationToken)
    {
        await using var owned = stream;
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxBytes)
            {
                return null;
            }
            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }
        return buffer.ToArray();
    }

    internal static MarkdownImageContent? Content(byte[] bytes, string? declared, string path)
    {
        if (ImageMediaType.Of(bytes, declared, path) is not { } mediaType)
        {
            return null;
        }
        try
        {
            return new MarkdownImageContent(mediaType, bytes);
        }
        catch (ArgumentException)
        {
            // A declared type with characters a media type does not allow is not written into the page.
            return null;
        }
    }
}
