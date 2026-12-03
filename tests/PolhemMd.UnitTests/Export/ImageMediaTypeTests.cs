using PolhemMd.Export;

namespace PolhemMd.UnitTests.Export;

public sealed class ImageMediaTypeTests
{
    [Theory(DisplayName = "A raster image is told by its bytes, whatever its name or declared type says")]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0 }, "image/png")]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }, "image/jpeg")]
    [InlineData(new byte[] { 0x47, 0x49, 0x46, 0x38, 0x39, 0x61 }, "image/gif")]
    [InlineData(new byte[] { 0x52, 0x49, 0x46, 0x46, 0, 0, 0, 0, 0x57, 0x45, 0x42, 0x50 }, "image/webp")]
    public void Sniffed(byte[] bytes, string expected) =>
        Assert.Equal(expected, ImageMediaType.Of(bytes, "text/plain", "picture.svg"));

    [Fact(DisplayName = "Without a known signature, the declared image type is taken, then the extension")]
    public void DeclaredThenExtension()
    {
        var svg = "<svg xmlns=\"http://www.w3.org/2000/svg\"/>"u8.ToArray();

        Assert.Equal("image/svg+xml", ImageMediaType.Of(svg, "IMAGE/SVG+XML", "/logo"));
        Assert.Equal("image/svg+xml", ImageMediaType.Of(svg, null, "/images/logo.SVG"));
        Assert.Equal("image/svg+xml", ImageMediaType.Of(svg, "application/octet-stream", "logo.svg"));
    }

    [Fact(DisplayName = "Bytes that are not an image, declared and named as something else, have no image type")]
    public void NotAnImage()
    {
        var page = "<html></html>"u8.ToArray();

        Assert.Null(ImageMediaType.Of(page, "text/html", "/index.html"));
        // A site that answers a missing image with a web page still has the image's name in the address.
        Assert.Null(ImageMediaType.Of(page, "text/html", "/logo.png"));
        Assert.Null(ImageMediaType.Of(page, null, null));
    }
}
