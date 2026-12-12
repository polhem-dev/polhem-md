using System.Net;
using System.Net.Http.Headers;
using System.Text;
using PolhemMd.Localization;

namespace PolhemMd.Documents;

/// <summary>Reads a Markdown document from the web, within a size and a time limit.</summary>
internal static class RemoteDocumentLoader
{
    /// <summary>The largest document read, in bytes; Markdown that size is far past what a person reads.</summary>
    public const int MaxBytes = 5 * 1024 * 1024;

    /// <summary>How long a document may take to arrive, its redirects included.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    private static readonly ProductInfoHeaderValue s_userAgent =
        new("PolhemMD", typeof(RemoteDocumentLoader).Assembly.GetName().Version?.ToString(3) ?? "0");

    /// <summary>A client that follows a few redirects, never from <c>https</c> to <c>http</c>.</summary>
    /// <remarks>
    /// In the browser the request goes through <c>fetch</c>, which follows redirects itself and has no
    /// <see cref="SocketsHttpHandler"/>; the browser refuses an <c>http</c> request from an <c>https</c> page.
    /// </remarks>
    public static HttpClient CreateClient() => new(OperatingSystem.IsBrowser()
        ? new HttpClientHandler()
        : new SocketsHttpHandler { AllowAutoRedirect = true, MaxAutomaticRedirections = 10 })
    {
        Timeout = System.Threading.Timeout.InfiniteTimeSpan,
    };

    /// <summary>Reads the Markdown or plain text at <paramref name="address"/>; a web page is refused.</summary>
    /// <exception cref="RemoteDocumentException">The text could not be had; the message says why.</exception>
    public static async Task<string> LoadAsync(HttpClient client, Uri address, CancellationToken cancellationToken) =>
        (await ReadAsync(client, address, page: false, cancellationToken)).Text;

    /// <summary>
    /// Reads the text at <paramref name="address"/>, a web page included, for the model to read; anything that is not
    /// text, such as an image or a PDF, is refused before it is downloaded.
    /// </summary>
    /// <exception cref="RemoteDocumentException">The text could not be had; the message says why.</exception>
    public static Task<RemoteText> LoadPageAsync(HttpClient client, Uri address, CancellationToken cancellationToken) =>
        ReadAsync(client, address, page: true, cancellationToken);

    /// <summary>Whether a media type is that of a web page.</summary>
    public static bool IsHtml(string? mediaType) => mediaType is "text/html" or "application/xhtml+xml";

    /// <summary>Whether a media type is text a person or a model can read, or unknown, which may be.</summary>
    private static bool IsText(string? mediaType) =>
        mediaType is null || mediaType.StartsWith("text/", StringComparison.OrdinalIgnoreCase)
        || mediaType.EndsWith("json", StringComparison.OrdinalIgnoreCase) || mediaType.EndsWith("xml", StringComparison.OrdinalIgnoreCase);

    private static async Task<RemoteText> ReadAsync(HttpClient client, Uri address, bool page, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, address);
            if (page)
            {
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/html"));
            }
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/markdown"));
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/plain", 0.9));
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("*/*", 0.1));
            // Many sites refuse a request that does not say which program sends it.
            request.Headers.UserAgent.Add(s_userAgent);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                throw new RemoteDocumentException(
                    response.StatusCode == HttpStatusCode.NotFound
                        ? Loc.T(nameof(Strings.Remote_NotFound))
                        : Loc.F(nameof(Strings.Remote_ServerError), (int)response.StatusCode),
                    statusCode: response.StatusCode);
            }
            var mediaType = response.Content.Headers.ContentType?.MediaType;
            // A web page is not the Markdown behind it; its file has an address of its own.
            if (!page && IsHtml(mediaType))
            {
                throw new RemoteDocumentException(Loc.T(nameof(Strings.Remote_NotMarkdown)));
            }
            if (page && !IsText(mediaType))
            {
                throw new RemoteDocumentException(Loc.F(nameof(Strings.Remote_NotText), mediaType));
            }
            if (response.Content.Headers.ContentLength > MaxBytes)
            {
                throw new RemoteDocumentException(Loc.T(nameof(Strings.Remote_TooLarge)));
            }
            var bytes = await ReadLimitedAsync(await response.Content.ReadAsStreamAsync(timeout.Token), timeout.Token);
            return new RemoteText(Decode(bytes, response.Content.Headers.ContentType?.CharSet), mediaType);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new RemoteDocumentException(Loc.T(nameof(Strings.Remote_TimedOut)), ex);
        }
        catch (HttpRequestException ex)
        {
            throw new RemoteDocumentException(Loc.T(nameof(Strings.Remote_NoConnection)), ex);
        }
    }

    private static async Task<byte[]> ReadLimitedAsync(Stream stream, CancellationToken cancellationToken)
    {
        await using var owned = stream;
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxBytes)
            {
                throw new RemoteDocumentException(Loc.T(nameof(Strings.Remote_TooLarge)));
            }
            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }
        return buffer.ToArray();
    }

    /// <summary>The text in the server's character set, or UTF-8, without a byte order mark.</summary>
    private static string Decode(byte[] bytes, string? charSet)
    {
        Encoding encoding = Encoding.UTF8;
        if (!string.IsNullOrWhiteSpace(charSet))
        {
            try
            {
                encoding = Encoding.GetEncoding(charSet.Trim('"'));
            }
            catch (ArgumentException)
            {
                // An unknown character set falls back to UTF-8, which nearly all Markdown is in.
            }
        }
        var text = encoding.GetString(bytes);
        return text.Length > 0 && text[0] == '﻿' ? text[1..] : text;
    }
}
