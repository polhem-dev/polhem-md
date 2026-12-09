namespace PolhemMd.Associations;

/// <summary>Finds the way this platform makes an app the default for Markdown files.</summary>
internal static class DefaultApps
{
    /// <summary>
    /// The registration for the running app, or <see langword="null"/> where the app cannot register itself: outside
    /// an app bundle on macOS, or when it runs through the <c>dotnet</c> host, which a registration would start instead.
    /// </summary>
    public static IDefaultAppRegistration? ForCurrentPlatform()
    {
        if (OperatingSystem.IsMacOS())
        {
            return MacDefaultApp.ForMainBundle();
        }
        if (OperatingSystem.IsWindows())
        {
            return WindowsDefaultApp.ForCurrentUser();
        }
        if (OperatingSystem.IsLinux())
        {
            return LinuxDefaultApp.ForCurrentUser(AppIconPng);
        }
        return null;
    }

    /// <summary>The app's icon as a PNG file, for the desktop entry.</summary>
    internal static MemoryStream AppIconPng()
    {
        var png = new MemoryStream();
        Theme.AppTheme.AppIcon.Save(png, Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
        png.Position = 0;
        return png;
    }

    /// <summary>The app's own executable, or <see langword="null"/> when it runs through the <c>dotnet</c> host.</summary>
    internal static string? Executable() =>
        Environment.ProcessPath is { } path
            && !string.Equals(Path.GetFileNameWithoutExtension(path), "dotnet", StringComparison.OrdinalIgnoreCase)
            ? path
            : null;
}
