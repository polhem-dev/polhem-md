using Avalonia.Headless.XUnit;
using PolhemMd.Credentials;
using PolhemMd.Settings;

namespace PolhemMd.UnitTests.Views;

public sealed class ExportTests : IDisposable
{
    private static readonly byte[] s_png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "A local document exports the editor's text with its images inside, its links to files as text, and the preview's settings")]
    public async Task LocalDocument()
    {
        var path = _temp.File("guide.md", "# Guide\n\n![logo](images/logo.png)\n\nSee [the notes](notes.md) and [the site](https://example.com/).\n");
        await File.WriteAllBytesAsync(_temp.File("images/logo.png"), s_png, TestContext.Current.CancellationToken);
        var workspace = NewWorkspace();
        workspace.Settings.EditorFont = EditorFont.Serif;
        workspace.Settings.Theme = ThemePreference.Dark;
        var window = workspace.NewWindow();
        await window.ActiveDocument.LoadFileAsync(path);
        // A change not yet saved is exported too.
        window.ActiveDocument.Editor.Markdown += "\nUnsaved line.\n";

        var page = await window.ActiveDocument.WriteHtmlPageAsync(TestContext.Current.CancellationToken);

        Assert.Contains("data:image/png;base64,", page, StringComparison.Ordinal);
        Assert.DoesNotContain("file:", page, StringComparison.Ordinal);
        Assert.DoesNotContain(_temp.Path, page, StringComparison.Ordinal);
        Assert.Contains("the notes", page, StringComparison.Ordinal);
        Assert.Contains("href=\"https://example.com/\"", page, StringComparison.Ordinal);
        Assert.Contains("Unsaved line.", page, StringComparison.Ordinal);
        Assert.Contains("\"Georgia\"", page, StringComparison.Ordinal);
        Assert.Contains("color-scheme: dark", page, StringComparison.Ordinal);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A web document exports the images of its own site, and those of other sites only once the user lets them load")]
    public async Task WebDocument()
    {
        const string Address = "https://example.com/docs/guide.md";
        var workspace = NewWorkspace();
        var handler = new FakeHttpHandler()
            .Text(Address, "# Guide\n\n![logo](logo.png)\n\n![pixel](https://tracker.test/pixel.png)\n", "text/markdown")
            .Answer("https://example.com/docs/logo.png", () => Png())
            .Answer("https://tracker.test/pixel.png", () => Png());
        workspace.Http = handler.Client();
        var window = workspace.NewWindow();
        window.ActiveDocument.Viewer.ImageLoader = (_, _) => Task.FromResult<Stream?>(null);
        await window.ActiveDocument.LoadAddressAsync(new Uri(Address));

        var held = await window.ActiveDocument.WriteHtmlPageAsync(TestContext.Current.CancellationToken);

        Assert.Contains("data:image/png;base64,", held, StringComparison.Ordinal);
        Assert.DoesNotContain("tracker.test", held, StringComparison.Ordinal);
        Assert.DoesNotContain(handler.Requests, u => u.Host == "tracker.test");

        window.ActiveDocument.LoadHeldBackImages();
        var loaded = await window.ActiveDocument.WriteHtmlPageAsync(TestContext.Current.CancellationToken);

        Assert.Contains(handler.Requests, u => u.Host == "tracker.test");
        Assert.Equal(2, loaded.Split("data:image/png;base64,").Length - 1);
        window.Close();
    }

    private static HttpResponseMessage Png()
    {
        var content = new ByteArrayContent(s_png);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = content };
    }

    private Workspace NewWorkspace() =>
        new(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
}
