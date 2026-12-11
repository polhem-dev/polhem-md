using System.Globalization;
using Avalonia;
using Avalonia.Media;
using PolhemMd;
using PolhemMd.Theme;

// Windows and Linux start a new process for each file opened from the file manager; it hands the file to the app that
// runs already and ends. macOS hands the file to the running app itself.
var singleView = PolhemMdApp.IsSingleViewLaunch(args);
SingleInstance? claim = null;
if (!OperatingSystem.IsMacOS() && !singleView)
{
    claim = SingleInstance.Start(SingleInstance.NameForCurrentUser(), [.. args.Where(File.Exists).Select(Path.GetFullPath)], out var handedOff);
    if (handedOff)
    {
        return 0;
    }
}
using var singleInstance = claim;

return AppBuilder.Configure(() => new PolhemMdApp { SingleInstance = singleInstance, SingleView = singleView })
    .UsePlatformDetect()
    .WithInterFont()
    // Inter has no CJK glyphs; these are the fonts the interface falls back to for them, the language's own first, and
    // then the colour emoji fonts.
    .With(new FontManagerOptions
    {
        DefaultFamilyName = AppFonts.Interface,
        FontFallbacks = [.. AppFonts.CjkFamilies(CultureInfo.CurrentUICulture).Select(name => new FontFallback { FontFamily = new FontFamily(name) }), .. ColorEmojiFonts.Fallbacks],
    })
    .AfterSetup(_ => FontManager.Current.AddFontCollection(new ColorEmojiFonts()))
    .StartWithClassicDesktopLifetime(args);
