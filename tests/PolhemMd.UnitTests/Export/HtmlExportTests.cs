using Polhem.Markdown;
using PolhemMd.Export;

namespace PolhemMd.UnitTests.Export;

public sealed class HtmlExportTests
{
    private static readonly Uri s_document = new("https://example.com/docs/guide.md");

    private static readonly MarkdownImageContent s_image = new("image/png", new byte[] { 1, 2, 3 });

    private const string Embedded = "data:image/png;base64,AQID";

    [Theory(DisplayName = "The suggested name is the document's, with .html in place of a Markdown extension")]
    [InlineData("notes.md", "notes.html")]
    [InlineData("README.markdown", "README.html")]
    [InlineData("Untitled", "Untitled.html")]
    [InlineData("v1.2 notes", "v1.2 notes.html")]
    public void SuggestedFileName(string displayName, string expected) =>
        Assert.Equal(expected, HtmlExport.SuggestedFileName(displayName));

    [Fact(DisplayName = "The images the preview loads are written into the page, and the CSS follows the package's")]
    public async Task EmbedsAllowedImages()
    {
        var read = new List<Uri>();

        var page = await WriteAsync("# Guide\n\n![logo](images/logo.png)\n", _ => true, source =>
        {
            read.Add(source);
            return s_image;
        }, styleSheet: "body { font-size: 15px; }\n");

        Assert.Equal(new Uri("https://example.com/docs/images/logo.png"), Assert.Single(read));
        Assert.Contains($"src=\"{Embedded}\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("images/logo.png", page, StringComparison.Ordinal);
        Assert.Contains("<title>Guide</title>", page, StringComparison.Ordinal);
        Assert.Contains("body { font-size: 15px; }", page, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "A held-back image is neither read nor linked to, and shows its alternative text")]
    public async Task HeldBackImage()
    {
        var read = new List<Uri>();

        var page = await WriteAsync(
            "![logo](images/logo.png)\n\n![pixel](https://tracker.test/pixel.gif)\n",
            source => source.Host == "example.com",
            source =>
            {
                read.Add(source);
                return s_image;
            });

        Assert.Equal(new Uri("https://example.com/docs/images/logo.png"), Assert.Single(read));
        Assert.Contains(Embedded, page, StringComparison.Ordinal);
        Assert.DoesNotContain("tracker.test", page, StringComparison.Ordinal);
        Assert.Contains("pixel", page, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "When every image is held back, none of them is linked to")]
    public async Task AllHeldBack()
    {
        var page = await WriteAsync("![a](https://tracker.test/a.gif)\n\n![b](https://other.test/b.gif)\n", _ => false, _ => s_image);

        Assert.DoesNotContain("tracker.test", page, StringComparison.Ordinal);
        Assert.DoesNotContain("other.test", page, StringComparison.Ordinal);
        Assert.DoesNotContain("<img", page, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "A held-back image on a host the page may link to is left blank rather than linked to")]
    public async Task HeldBackOnAnAllowedHost()
    {
        // The preview loads the http image of an http document, but not the same site's https one; the page may link to
        // the host, so the https image is blanked out.
        var document = new Uri("http://example.com/guide.md");

        var page = await WriteAsync(
            "![own](http://example.com/own.png)\n\n![other](https://example.com/other.png)\n",
            source => source.Scheme == Uri.UriSchemeHttp,
            source => source.Scheme == Uri.UriSchemeHttp ? s_image : null,
            document: document);

        Assert.Contains(Embedded, page, StringComparison.Ordinal);
        Assert.DoesNotContain("https://example.com/other.png", page, StringComparison.Ordinal);
        Assert.Contains("data:image/gif;base64,", page, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "An image the preview loads that cannot be read stays a link, as it would without the export")]
    public async Task UnreadableAllowedImage()
    {
        var page = await WriteAsync("![logo](images/logo.png)\n", _ => true, _ => null);

        Assert.Contains("src=\"https://example.com/docs/images/logo.png\"", page, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "A local image that cannot be read is left blank, so the page never names the user's folders")]
    public async Task UnreadableLocalImage()
    {
        using var temp = new TempDirectory();
        var folder = new Uri(temp.Path + Path.DirectorySeparatorChar);

        var page = await WriteAsync(
            "![shown](shown.png)\n\n![missing](missing.png)\n",
            _ => true,
            source => source.AbsolutePath.EndsWith("shown.png", StringComparison.Ordinal) ? s_image : null,
            document: folder,
            schemes: ["file"]);

        Assert.Contains(Embedded, page, StringComparison.Ordinal);
        Assert.Contains("data:image/gif;base64,", page, StringComparison.Ordinal);
        Assert.DoesNotContain("file:", page, StringComparison.Ordinal);
    }

    private static Task<string> WriteAsync(
        string markdown,
        Func<Uri, bool> allows,
        Func<Uri, MarkdownImageContent?> read,
        string styleSheet = "",
        Uri? document = null,
        string[]? schemes = null) =>
        HtmlExport.WritePageAsync(
            markdown,
            () =>
            {
                var options = new MarkdownOptions { BaseUri = document ?? s_document };
                options.AllowedImageSchemes.Add((document ?? s_document).Scheme);
                foreach (var scheme in schemes ?? [])
                {
                    options.AllowedImageSchemes.Add(scheme);
                }
                return options;
            },
            styleSheet,
            allows,
            (source, _) => Task.FromResult(read(source)),
            TestContext.Current.CancellationToken);
}
