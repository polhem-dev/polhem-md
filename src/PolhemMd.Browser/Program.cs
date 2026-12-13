using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Browser;
using Avalonia.Media;
using PolhemMd;
using PolhemMd.Settings;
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

// A window this wide or wider starts with the desktop layout (polhem-dev/polhem-md#255); args[1] is its width in CSS
// pixels. The layout stays as it is when the window is resized afterwards.
const double wideWidth = 900;
var wide = args.Length > 1 && double.TryParse(args[1], System.Globalization.CultureInfo.InvariantCulture, out var width) && width >= wideWidth;

// The data folder is put back from IndexedDB before the app reads its settings, and what changes in it is copied back
// every second (polhem-dev/polhem-md#240).
var data = new FolderMirror(Path.GetDirectoryName(SettingsStore.ForCurrentUser().Path)!, BrowserData.Instance);
try
{
    await data.RestoreAsync();
}
catch (System.Runtime.InteropServices.JavaScript.JSException ex)
{
    Console.WriteLine($"No saved data: {ex.Message}");
}

await AppBuilder.Configure(() => new BrowserApp { WideLayout = wide, PageAddress = new Uri(args[0]), PageOrigin = new Uri(args[0]).GetLeftPart(UriPartial.Authority) })
    .WithInterFont()
    .With(new FontManagerOptions
    {
        DefaultFamilyName = AppFonts.Interface,
        FontFallbacks = cjkFont is null ? [] : [new FontFallback { FontFamily = new FontFamily($"{DownloadedFonts.CollectionKey}#Noto Sans TC") }],
    })
    .AfterSetup(_ =>
    {
        BrowserData.KeepSynced(data);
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
