using System.Globalization;
using Avalonia;
using Avalonia.Media;
using PolhemMd;
using PolhemMd.Theme;

AppBuilder.Configure<PolhemMdApp>()
    .UsePlatformDetect()
    .ConfigureFonts(fonts => fonts.AddFontCollection(AppFonts.Collection()))
    // Geist has no CJK glyphs; these are the fonts the interface falls back to for them, the language's own first.
    .With(new FontManagerOptions
    {
        DefaultFamilyName = AppFonts.Interface,
        FontFallbacks = [.. AppFonts.CjkFamilies(CultureInfo.CurrentUICulture).Select(name => new FontFallback { FontFamily = new FontFamily(name) })],
    })
    .StartWithClassicDesktopLifetime(args);
