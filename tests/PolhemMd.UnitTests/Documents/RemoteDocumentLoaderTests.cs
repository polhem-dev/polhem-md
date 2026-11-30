using System.Net;
using System.Text;
using PolhemMd.Documents;

namespace PolhemMd.UnitTests.Documents;

public sealed class RemoteDocumentLoaderTests
{
    private static readonly Uri s_address = new("https://example.com/notes.md");

    [Fact(DisplayName = "A document is read in its character set, without a byte order mark")]
    public async Task ReadsText()
    {
        var handler = new FakeHttpHandler().Text(s_address.ToString(), "﻿# Notes\n\n中文", "text/markdown");

        var text = await RemoteDocumentLoader.LoadAsync(handler.Client(), s_address, CancellationToken.None);

        Assert.Equal("# Notes\n\n中文", text);
    }

    [Fact(DisplayName = "A missing document, a server error and a web page say why they cannot be read")]
    public async Task Refuses()
    {
        var handler = new FakeHttpHandler()
            .Text("https://example.com/page.md", "<html></html>", "text/html")
            .Answer("https://example.com/error.md", () => new HttpResponseMessage(HttpStatusCode.InternalServerError));

        var missing = await Assert.ThrowsAsync<RemoteDocumentException>(() => RemoteDocumentLoader.LoadAsync(handler.Client(), s_address, CancellationToken.None));
        var error = await Assert.ThrowsAsync<RemoteDocumentException>(() => RemoteDocumentLoader.LoadAsync(handler.Client(), new Uri("https://example.com/error.md"), CancellationToken.None));
        var page = await Assert.ThrowsAsync<RemoteDocumentException>(() => RemoteDocumentLoader.LoadAsync(handler.Client(), new Uri("https://example.com/page.md"), CancellationToken.None));

        Assert.Contains("nothing was found", missing.Message, StringComparison.Ordinal);
        Assert.Contains("500", error.Message, StringComparison.Ordinal);
        Assert.Contains("web page", page.Message, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "A document over the size limit is refused, whether its length is given or not")]
    public async Task TooLarge()
    {
        var big = new string('a', RemoteDocumentLoader.MaxBytes + 1);
        var handler = new FakeHttpHandler()
            .Text(s_address.ToString(), big)
            .Answer("https://example.com/stream.md", () => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StreamContent(new UnknownLengthStream(Encoding.UTF8.GetBytes(big))),
            });

        await Assert.ThrowsAsync<RemoteDocumentException>(() => RemoteDocumentLoader.LoadAsync(handler.Client(), s_address, CancellationToken.None));
        await Assert.ThrowsAsync<RemoteDocumentException>(() => RemoteDocumentLoader.LoadAsync(handler.Client(), new Uri("https://example.com/stream.md"), CancellationToken.None));
    }

    /// <summary>A stream that does not tell its length, as a response without Content-Length.</summary>
    private sealed class UnknownLengthStream(byte[] data) : MemoryStream(data)
    {
        public override bool CanSeek => false;
    }
}
