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

    /// <summary>A client that follows a few redirects, never from <c>https</c> to <c>http</c>.</summary>
    public static HttpClient CreateClient() => new(new SocketsHttpHandler { AllowAutoRedirect = true, MaxAutomaticRedirections = 10 })
    {
        Timeout = System.Threading.Timeout.InfiniteTimeSpan,
    };

    /// <summary>Reads the text at <paramref name="address"/>.</summary>
    /// <exception cref="RemoteDocumentException">The text could not be had; the message says why.</exception>
    public static async Task<string> LoadAsync(HttpClient client, Uri address, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, address);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/markdown"));
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/plain", 0.9));
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("*/*", 0.1));
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                throw new RemoteDocumentException(response.StatusCode == HttpStatusCode.NotFound
                    ? Loc.T(nameof(Strings.Remote_NotFound))
                    : Loc.F(nameof(Strings.Remote_ServerError), (int)response.StatusCode));
            }
            // A web page is not the Markdown behind it; its file has an address of its own.
            if (response.Content.Headers.ContentType?.MediaType is "text/html" or "application/xhtml+xml")
            {
                throw new RemoteDocumentException(Loc.T(nameof(Strings.Remote_NotMarkdown)));
            }
            if (response.Content.Headers.ContentLength > MaxBytes)
            {
                throw new RemoteDocumentException(Loc.T(nameof(Strings.Remote_TooLarge)));
            }
            var bytes = await ReadLimitedAsync(await response.Content.ReadAsStreamAsync(timeout.Token), timeout.Token);
            return Decode(bytes, response.Content.Headers.ContentType?.CharSet);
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
            buffer.Write(chunk, 0, read);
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
