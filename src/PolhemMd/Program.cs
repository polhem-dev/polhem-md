using System.Globalization;
using Avalonia;
using Avalonia.Media;
using PolhemMd;
using PolhemMd.Theme;

AppBuilder.Configure<PolhemMdApp>()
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
