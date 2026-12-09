using System.Runtime.Versioning;
using PolhemMd.Associations;

namespace PolhemMd.UnitTests.Associations;

/// <summary>
/// Only reads what Launch Services knows: changing the default would ask the user in a Finder dialog. Every test skips
/// at once on other systems, which is what lets the class be marked for macOS only.
/// </summary>
[SupportedOSPlatform("macos")]
public sealed class MacDefaultAppTests
{
    [Fact(DisplayName = "On macOS the app is the default only when Launch Services names its bundle for Markdown")]
    public void ReadsDefault()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Only macOS has Launch Services.");

        Assert.False(new MacDefaultApp("dev.polhem.md.tests.never-installed").IsDefault());
        if (MacDefaultApp.DefaultHandler() is { } handler)
        {
            Assert.True(new MacDefaultApp(handler.ToUpperInvariant()).IsDefault());
        }
    }

    [Fact(DisplayName = "On macOS the registration names the running bundle, and the test host runs outside one")]
    public void ForMainBundle()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Only macOS has Launch Services.");

        Assert.Equal(MacDefaultApp.ForMainBundle() is not null, DefaultApps.ForCurrentPlatform() is not null);
        Assert.Null(MacDefaultApp.ForMainBundle()?.SystemSettingsPage);
    }
}
