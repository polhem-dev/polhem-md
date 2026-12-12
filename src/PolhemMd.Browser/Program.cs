using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Browser;
using Avalonia.Media;
using PolhemMd;
using PolhemMd.Theme;

[assembly: SupportedOSPlatform("browser")]

// A canvas cannot reach the system's fonts, so the browser has no font for Chinese, Japanese or Korean text. The page
// serves one next to the app, under fonts/, and the app downloads it before it starts; without it that text shows as
// boxes. args[0] is the page's address, which main.js passes.
byte[]? cjkFont = null;
using (var http = new HttpClient())
{
    try
    {
        cjkFont = await http.GetByteArrayAsync(new Uri(new Uri(args[0]), "fonts/NotoSansTC-Regular.otf"));
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"No CJK font: {ex.Message}");
    }
}

await AppBuilder.Configure<SingleViewApp>()
    .WithInterFont()
    .With(new FontManagerOptions
    {
        DefaultFamilyName = AppFonts.Interface,
        FontFallbacks = cjkFont is null ? [] : [new FontFallback { FontFamily = new FontFamily($"{DownloadedFonts.CollectionKey}#Noto Sans TC") }],
    })
    .AfterSetup(_ =>
    {
        if (cjkFont is not null)
        {
            // The public API reads a font from a file, so the font goes to the runtime's in-memory file system first.
            var path = Path.Combine(Path.GetTempPath(), "NotoSansTC-Regular.otf");
            File.WriteAllBytes(path, cjkFont);
            var fonts = new DownloadedFonts();
            if (fonts.TryAddFontSource(new Uri(path)))
            {
                FontManager.Current.AddFontCollection(fonts);
            }
        }
    })
    .StartBrowserAppAsync("out");
