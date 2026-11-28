using Avalonia;
using PolhemMd;

AppBuilder.Configure<PolhemMdApp>()
    .UsePlatformDetect()
    .WithInterFont()
    .StartWithClassicDesktopLifetime(args);
