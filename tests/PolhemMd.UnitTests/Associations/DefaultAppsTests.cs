using Avalonia.Headless.XUnit;
using PolhemMd.Associations;

namespace PolhemMd.UnitTests.Associations;

public sealed class DefaultAppsTests
{
    [Fact(DisplayName = "The executable a registration starts is the app's own, never the dotnet host")]
    public void Executable()
    {
        var executable = DefaultApps.Executable();

        Assert.True(executable is null || !Path.GetFileNameWithoutExtension(executable).Equals("dotnet", StringComparison.OrdinalIgnoreCase));
    }

    [AvaloniaFact(DisplayName = "The icon written for the desktop entry is the app's icon as a PNG file")]
    public void IconIsPng()
    {
        using var png = DefaultApps.AppIconPng();

        Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], png.ToArray()[..4]);
    }
}
