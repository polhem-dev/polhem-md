using Avalonia.Headless.XUnit;
using PolhemMd.Credentials;
using PolhemMd.Settings;

namespace PolhemMd.UnitTests.Views;

public sealed class ExportTests : IDisposable
{
    private static readonly byte[] s_png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

    /// <summary>A real image of one pixel, which the viewer can decode and draw.</summary>
    private static readonly byte[] s_pixel = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "A local document exports the editor's text with its images inside, its links to files as text, and the preview's settings")]
    public async Task LocalDocument()
    {
        var path = _temp.File("guide.md", "# Guide\n\n![logo](images/logo.png)\n\nSee [the notes](notes.md) and [the site](https://example.com/).\n");
        await File.WriteAllBytesAsync(_temp.File("images/logo.png"), s_png, TestContext.Current.CancellationToken);
        var appSession = NewAppSession();
        appSession.Settings.EditorFont = EditorFont.Serif;
        appSession.Settings.Theme = ThemePreference.Dark;
        var window = appSession.NewWindow();
        await window.Workbench.ActiveDocument.LoadFileAsync(path);
        // A change not yet saved is exported too.
        window.Workbench.ActiveDocument.Editor.Markdown += "\nUnsaved line.\n";

        var page = await window.Workbench.ActiveDocument.WriteHtmlPageAsync(TestContext.Current.CancellationToken);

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

    [AvaloniaFact(DisplayName = "On the desktop the menu bar exports, so the toolbar has no export button")]
    public void NoToolbarButtonWithMenuBar()
    {
        var window = NewAppSession().NewWindow();
        Assert.Null(window.Workbench.ExportButton);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "An export to a file handed over without a path is written through the picked item")]
    public async Task PickedItemWithoutPath()
    {
        var path = _temp.File("guide.pdf", "an older and longer export");
        var window = NewAppSession().NewWindow();
        var picked = await window.StorageProvider.TryGetFileFromPathAsync(new Uri(path));

        await window.Workbench.ActiveDocument.ExportToAsync(picked!, null, () => Task.FromResult("%PDF"u8.ToArray()));

        Assert.Equal("%PDF", File.ReadAllText(path));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A web document exports the images of its own site, and those of other sites only once the user lets them load")]
    public async Task WebDocument()
    {
        const string Address = "https://example.com/docs/guide.md";
        var appSession = NewAppSession();
        var handler = new FakeHttpHandler()
            .Text(Address, "# Guide\n\n![logo](logo.png)\n\n![pixel](https://tracker.test/pixel.png)\n", "text/markdown")
            .Answer("https://example.com/docs/logo.png", () => Png())
            .Answer("https://tracker.test/pixel.png", () => Png());
        appSession.Http = handler.Client();
        var window = appSession.NewWindow();
        window.Workbench.ActiveDocument.Viewer.ImageLoader = (_, _) => Task.FromResult<Stream?>(null);
        await window.Workbench.ActiveDocument.LoadAddressAsync(new Uri(Address));

        var held = await window.Workbench.ActiveDocument.WriteHtmlPageAsync(TestContext.Current.CancellationToken);

        Assert.Contains("data:image/png;base64,", held, StringComparison.Ordinal);
        Assert.DoesNotContain("tracker.test", held, StringComparison.Ordinal);
        Assert.DoesNotContain(handler.Requests, u => u.Host == "tracker.test");

        window.Workbench.ActiveDocument.LoadHeldBackImages();
        var loaded = await window.Workbench.ActiveDocument.WriteHtmlPageAsync(TestContext.Current.CancellationToken);

        Assert.Contains(handler.Requests, u => u.Host == "tracker.test");
        Assert.Equal(2, loaded.Split("data:image/png;base64,").Length - 1);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A PDF has the editor's text on pages, its web links clickable, its file links not, and its CJK text searchable")]
    public async Task PdfOfALocalDocument()
    {
        var lines = string.Join("\n\n", Enumerable.Range(1, 60).Select(i => $"Paragraph {i}: 一人心工日。"));
        var path = _temp.File("guide.md", $"# Guide\n\n![logo](images/logo.png)\n\nSee [the notes](notes.md) and [the site](https://example.com/).\n\n```csharp\nvar x = 1;\n```\n\n{lines}\n");
        await File.WriteAllBytesAsync(_temp.File("images/logo.png"), s_pixel, TestContext.Current.CancellationToken);
        var appSession = NewAppSession();
        appSession.Settings.Theme = ThemePreference.Dark;
        var window = appSession.NewWindow();
        await window.Workbench.ActiveDocument.LoadFileAsync(path);
        window.Workbench.ActiveDocument.Editor.Markdown += "\nUnsaved line.\n";

        SetMainWindow(window);
        var pdf = await window.Workbench.ActiveDocument.WritePdfAsync(TestContext.Current.CancellationToken);

        var text = System.Text.Encoding.Latin1.GetString(pdf);
        Assert.StartsWith("%PDF-", text, StringComparison.Ordinal);
        Assert.True(text.Split("/Type /Page\n").Length - 1 > 1, "The text should run over more than one page.");
        Assert.Contains("(https://example.com/)", text, StringComparison.Ordinal);
        Assert.DoesNotContain("file:", text, StringComparison.Ordinal);
        Assert.DoesNotContain(_temp.Path, text, StringComparison.Ordinal);
        Assert.Contains("/Title (Guide)", text, StringComparison.Ordinal);
        PdfFile.AssertOffsetsMatch(pdf);
        Assert.Contains("/Subtype /Image", text, StringComparison.Ordinal);
        // The text is written as text: the fonts map their glyphs back to the characters drawn.
        var targets = PdfFile.Targets(PdfFile.ToUnicodeTables(pdf)).ToList();
        Assert.Contains("0050", targets);
        if (OperatingSystem.IsMacOS())
        {
            // PingFang maps 一 to the Kangxi radical drawn the same, which the export writes back as the ideograph.
            Assert.Contains("4E00", targets);
        }
        Assert.DoesNotContain(targets, t => t.StartsWith("2F", StringComparison.OrdinalIgnoreCase) && t.Length == 4 && t[2] <= 'D');
        // The viewer the PDF was laid out in is gone, leaving the preview the user sees.
        Assert.Same(window.Workbench.ActiveDocument.Viewer, Assert.Single(Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window.Workbench.ActiveDocument).OfType<Polhem.Markdown.Avalonia.MarkdownViewer>()));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A PDF of a web document fetches no image the preview holds back")]
    public async Task PdfOfAWebDocument()
    {
        const string Address = "https://example.com/docs/guide.md";
        var appSession = NewAppSession();
        var handler = new FakeHttpHandler()
            .Text(Address, "# Guide\n\n![logo](logo.png)\n\n![pixel](https://tracker.test/pixel.png)\n", "text/markdown")
            .Answer("https://example.com/docs/logo.png", () => Png())
            .Answer("https://tracker.test/pixel.png", () => Png());
        appSession.Http = handler.Client();
        var window = appSession.NewWindow();
        window.Workbench.ActiveDocument.Viewer.ImageLoader = (_, _) => Task.FromResult<Stream?>(null);
        await window.Workbench.ActiveDocument.LoadAddressAsync(new Uri(Address));

        SetMainWindow(window);
        var pdf = await window.Workbench.ActiveDocument.WritePdfAsync(TestContext.Current.CancellationToken);

        Assert.StartsWith("%PDF-", System.Text.Encoding.Latin1.GetString(pdf), StringComparison.Ordinal);
        Assert.Contains(handler.Requests, u => u.AbsoluteUri == "https://example.com/docs/logo.png");
        Assert.DoesNotContain(handler.Requests, u => u.Host == "tracker.test");
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Front matter is hidden in the preview and exports until the setting shows it, and its title names them either way")]
    public async Task FrontMatterFollowsSetting()
    {
        var path = _temp.File("index.md", "---\ntitle: Hello Hugo\ntags: [blog]\n---\n\n## Body\n");
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await window.Workbench.ActiveDocument.LoadFileAsync(path);
        SetMainWindow(window);

        Assert.False(window.Workbench.ActiveDocument.Viewer.Options!.ShowFrontMatter);
        var hidden = await window.Workbench.ActiveDocument.WriteHtmlPageAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain("class=\"pmd-front-matter", hidden, StringComparison.Ordinal);
        Assert.Contains("<title>Hello Hugo</title>", hidden, StringComparison.Ordinal);
        var pdf = System.Text.Encoding.Latin1.GetString(await window.Workbench.ActiveDocument.WritePdfAsync(TestContext.Current.CancellationToken));
        Assert.Contains("/Title (Hello Hugo)", pdf, StringComparison.Ordinal);

        appSession.Settings.ShowFrontMatter = true;
        appSession.OnSettingsChanged();

        Assert.True(window.Workbench.ActiveDocument.Viewer.Options!.ShowFrontMatter);
        var shown = await window.Workbench.ActiveDocument.WriteHtmlPageAsync(TestContext.Current.CancellationToken);
        Assert.Contains("class=\"pmd-front-matter-title\"", shown, StringComparison.Ordinal);
        Assert.Contains("<title>Hello Hugo</title>", shown, StringComparison.Ordinal);
        window.Close();
    }

    /// <summary>Names <paramref name="window"/> as the one <see cref="Polhem.Markdown.Avalonia.MarkdownPdf"/> lays its text out in.</summary>
    /// <remarks>
    /// NOTE: the tests' desktop lifetime is never started, and from Avalonia 12.2 a lifetime lists no window until it
    /// starts, so the package falls back to the main window. The app's started lifetime lists its windows.
    /// </remarks>
    private static void SetMainWindow(Avalonia.Controls.Window window)
    {
        var desktop = Assert.IsType<Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime>(Avalonia.Application.Current?.ApplicationLifetime, exactMatch: false);
        desktop.MainWindow = window;
    }

    private static HttpResponseMessage Png()
    {
        var content = new ByteArrayContent(s_png);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = content };
    }

    private AppSession NewAppSession() =>
        new(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
}
