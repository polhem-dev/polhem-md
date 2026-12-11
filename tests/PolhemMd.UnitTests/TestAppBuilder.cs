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
        AppBuilder.Configure<TestApp>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .With(new Avalonia.Media.FontManagerOptions { FontFallbacks = [.. PolhemMd.Theme.ColorEmojiFonts.Fallbacks] })
            .AfterSetup(_ => Avalonia.Media.FontManager.Current.AddFontCollection(new PolhemMd.Theme.ColorEmojiFonts()));
}

/// <summary>
/// The app's theme, without the app session <see cref="PolhemMdApp"/> starts with the user's settings and keyring.
/// </summary>
public sealed class TestApp : Application
{
    public override void RegisterServices()
    {
        // NOTE: a desktop lifetime, as the app has, names the window MarkdownPdf lays its text out in. The headless
        // platform sets none, and a lifetime can only be set before the services are registered. It is never started, so
        // closing a window shuts nothing down.
        ApplicationLifetime = new Avalonia.Controls.ApplicationLifetimes.ClassicDesktopStyleApplicationLifetime();
        base.RegisterServices();
    }

    public override void Initialize() => PolhemMd.Theme.AppTheme.AddTo(this);
}
