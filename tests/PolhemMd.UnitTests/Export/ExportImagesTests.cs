using System.Net;
using System.Net.Http.Headers;
using PolhemMd.Export;

namespace PolhemMd.UnitTests.Export;

public sealed class ExportImagesTests : IDisposable
{
    private static readonly byte[] s_png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact(DisplayName = "A local image is read with its type, and a missing file or one that is not an image is not")]
    public async Task LocalFiles()
    {
        var image = _temp.File("images/logo.png");
        await File.WriteAllBytesAsync(image, s_png, TestContext.Current.CancellationToken);
        var text = _temp.File("notes.txt", "not an image");
        var http = new FakeHttpHandler().Client();

        var content = await ExportImages.ReadAsync(new Uri(image), http, TestContext.Current.CancellationToken);
        var missing = await ExportImages.ReadAsync(new Uri(Path.Combine(_temp.Path, "gone.png")), http, TestContext.Current.CancellationToken);
        var notImage = await ExportImages.ReadAsync(new Uri(text), http, TestContext.Current.CancellationToken);

        Assert.NotNull(content);
        Assert.Equal("image/png", content.MediaType);
        Assert.Equal(s_png, content.Data.ToArray());
        Assert.Null(missing);
        Assert.Null(notImage);
    }

    [Fact(DisplayName = "A local image over the size limit is not read")]
    public async Task LocalTooLarge()
    {
        var path = _temp.File("huge.png");
        await using (var stream = File.Create(path))
        {
            await stream.WriteAsync(s_png, TestContext.Current.CancellationToken);
            stream.SetLength(ExportImages.MaxBytes + 1);
        }

        Assert.Null(await ExportImages.ReadAsync(new Uri(path), new FakeHttpHandler().Client(), TestContext.Current.CancellationToken));
    }

    [Fact(DisplayName = "An image on a share of another computer is never read")]
    public async Task Share()
    {
        Assert.Null(await ExportImages.ReadAsync(new Uri("file://server/share/logo.png"), new FakeHttpHandler().Client(), TestContext.Current.CancellationToken));
    }

    [Fact(DisplayName = "An image on the web is read with the type its server declares or its bytes show")]
    public async Task Downloads()
    {
        var handler = new FakeHttpHandler()
            .Answer("https://example.com/logo", () => Bytes("<svg/>"u8.ToArray(), "image/svg+xml"))
            .Answer("https://example.com/photo", () => Bytes(s_png, "application/octet-stream"));

        var svg = await ExportImages.ReadAsync(new Uri("https://example.com/logo"), handler.Client(), TestContext.Current.CancellationToken);
        var png = await ExportImages.ReadAsync(new Uri("https://example.com/photo"), handler.Client(), TestContext.Current.CancellationToken);

        Assert.Equal("image/svg+xml", svg?.MediaType);
        Assert.Equal("image/png", png?.MediaType);
    }

    [Fact(DisplayName = "A server error, a web page, an unreachable server and an image over the size limit give nothing")]
    public async Task DownloadFailures()
    {
        var handler = new FakeHttpHandler()
            .Answer("https://example.com/error.png", () => new HttpResponseMessage(HttpStatusCode.InternalServerError))
            .Text("https://example.com/page.png", "<html></html>", "text/html")
            .Answer("https://example.com/down.png", () => throw new HttpRequestException("refused"))
            .Answer("https://example.com/huge.png", () => Bytes(new byte[ExportImages.MaxBytes + 1], "image/png"));

        foreach (var name in new[] { "error", "page", "down", "huge", "missing" })
        {
            Assert.Null(await ExportImages.ReadAsync(new Uri($"https://example.com/{name}.png"), handler.Client(), TestContext.Current.CancellationToken));
        }
    }

    [Fact(DisplayName = "An address of another scheme is not read")]
    public async Task OtherScheme()
    {
        var handler = new FakeHttpHandler();

        Assert.Null(await ExportImages.ReadAsync(new Uri("ftp://example.com/logo.png"), handler.Client(), TestContext.Current.CancellationToken));
        Assert.Empty(handler.Requests);
    }

    private static HttpResponseMessage Bytes(byte[] bytes, string mediaType)
    {
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue(mediaType);
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }
}
