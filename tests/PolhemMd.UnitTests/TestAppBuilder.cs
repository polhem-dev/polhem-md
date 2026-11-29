using Avalonia;
using Avalonia.Headless;
using PolhemMd.UnitTests;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]

namespace PolhemMd.UnitTests;

/// <summary>
/// Runs the app's theme on Avalonia's headless platform, with Skia drawing real text so a window can be laid out and
/// captured.
/// </summary>
public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<PolhemMdApp>()
            .ConfigureFonts(fonts => fonts.AddFontCollection(PolhemMd.Theme.AppFonts.Collection()))
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
