using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Browser;
using Avalonia.Media;
using PolhemMd;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Theme;

[assembly: SupportedOSPlatform("browser")]

// A window this wide or wider starts with the desktop layout (polhem-dev/polhem-md#255); args[1] is its width in CSS
// pixels. The layout stays as it is when the window is resized afterwards.
const double wideWidth = 900;
// args[2] says whether the browser runs on a Mac, whose keyboard takes Cmd for the app's commands
// (polhem-dev/polhem-md#311). It is set before any shortcut is made.
PolhemMd.Views.Shortcuts.IsMac = args.Length > 2 && args[2] == "true";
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

// A canvas cannot reach the system's fonts, so the browser has no font for Chinese, Japanese or Korean text. The page
// serves one for each interface language under fonts/, and the app downloads the one of the language it starts in;
// without it that text shows as boxes. args[0] is the page's address, which main.js passes.
var culture = Loc.Resolve(SettingsStore.ForCurrentUser().Load().Language);
var fonts = new DownloadedFonts(new Uri(args[0]));
var cjkFont = await fonts.DownloadAsync(culture);

await AppBuilder.Configure(() => new BrowserApp { WideLayout = wide, PageAddress = new Uri(args[0]), PageOrigin = new Uri(args[0]).GetLeftPart(UriPartial.Authority) })
    .WithInterFont()
    .With(new FontManagerOptions
    {
        DefaultFamilyName = AppFonts.Interface,
        FontFallbacks = [.. AppFonts.BrowserFallbacks(culture).Select(name => new FontFallback { FontFamily = new FontFamily(name) })],
    })
    .AfterSetup(builder =>
    {
        BrowserData.KeepSynced(data);
        if (cjkFont is not null)
        {
            fonts.Add(culture, cjkFont);
        }
        // Another language's font is downloaded when the user switches to it; until it arrives that language's own
        // characters show as boxes.
        BrowserApp.SetPageLanguage(culture.Name);
        Loc.CultureChanged += (_, _) =>
        {
            _ = fonts.EnsureAsync(Loc.Culture);
            BrowserApp.SetPageLanguage(Loc.Culture.Name);
        };
        // The emoji font is large and few documents need it at once, so it does not hold up the start.
        _ = fonts.AddEmojiAsync();
    })
    .StartBrowserAppAsync("out");
