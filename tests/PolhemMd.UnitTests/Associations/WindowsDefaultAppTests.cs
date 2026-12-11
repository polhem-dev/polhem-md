using System.Runtime.Versioning;
using Microsoft.Win32;
using PolhemMd.Associations;

namespace PolhemMd.UnitTests.Associations;

/// <summary>
/// The registration is written under a key of the test's own, which is deleted afterwards. Every test skips at once on
/// other systems, which is what lets the class be marked for Windows only.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsDefaultAppTests : IDisposable
{
    private const string Executable = @"C:\Users\u\Apps\Polhem MD.exe";
    private readonly string _software = $@"Software\PolhemMdTests\{Guid.NewGuid():N}";

    public void Dispose()
    {
        if (OperatingSystem.IsWindows())
        {
            Registry.CurrentUser.DeleteSubKeyTree(_software, throwOnMissingSubKey: false);
        }
    }

    [Fact(DisplayName = "On Windows the app registers for Markdown files and leaves the choice to Windows Settings")]
    public void Registers()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows has the registry.");
        var app = new WindowsDefaultApp(_software, Executable);

        Assert.Equal(DefaultAppResult.ChooseInSystemSettings, app.MakeDefault());

        Assert.Equal("\"C:\\Users\\u\\Apps\\Polhem MD.exe\" \"%1\"", Read($@"Classes\{WindowsDefaultApp.ProgId}\shell\open\command", null));
        Assert.Equal(WindowsDefaultApp.ProgId, Read($@"{WindowsDefaultApp.ApplicationName}\Capabilities\FileAssociations", ".markdown"));
        Assert.Equal($@"{_software}\{WindowsDefaultApp.ApplicationName}\Capabilities", Read("RegisteredApplications", WindowsDefaultApp.ApplicationName));
        Assert.Contains(WindowsDefaultApp.ProgId, Names(@"Classes\.md\OpenWithProgids"));
        Assert.Equal("ms-settings:defaultapps?registeredAppUser=Polhem%20MD", app.SystemSettingsPage?.OriginalString);
        Assert.False(app.IsDefault());
    }

    [Theory(DisplayName = "On Windows the app is the default once the user's choice for .md names it")]
    [InlineData("UserChoice", WindowsDefaultApp.ProgId, true)]
    [InlineData(@"UserChoiceLatest\ProgId", WindowsDefaultApp.ProgId, true)]
    [InlineData("UserChoice", @"Applications\Polhem MD.exe", true)]
    [InlineData("UserChoice", "VSCode.md", false)]
    public void ReadsChoice(string key, string progId, bool expected)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows has the registry.");
        Write($@"Microsoft\Windows\CurrentVersion\Explorer\FileExts\.md\{key}", "ProgId", progId);

        Assert.Equal(expected, new WindowsDefaultApp(_software, Executable).IsDefault());
    }

    [Theory(DisplayName = "On Windows 11 24H2 and later the newer choice counts, whatever the older key still names")]
    [InlineData(WindowsDefaultApp.ProgId, @"Applications\VSLauncher.exe", true)]
    [InlineData("VSCode.md", WindowsDefaultApp.ProgId, false)]
    public void PrefersLatestChoice(string latest, string older, bool expected)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows has the registry.");
        Write(@"Microsoft\Windows\CurrentVersion\Explorer\FileExts\.md\UserChoiceLatest\ProgId", "ProgId", latest);
        Write(@"Microsoft\Windows\CurrentVersion\Explorer\FileExts\.md\UserChoice", "ProgId", older);

        Assert.Equal(expected, new WindowsDefaultApp(_software, Executable).IsDefault());
    }

    [Fact(DisplayName = "On Windows a registered app that moved points its registration at its new place when it starts")]
    public void RefreshesAfterMove()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows has the registry.");
        new WindowsDefaultApp(_software, Executable).Register();

        new WindowsDefaultApp(_software, @"D:\Polhem MD.exe").Refresh();

        Assert.Equal("\"D:\\Polhem MD.exe\" \"%1\"", Read($@"Classes\{WindowsDefaultApp.ProgId}\shell\open\command", null));
    }

    [Fact(DisplayName = "On Windows an app never registered writes nothing when it starts")]
    public void RefreshWithoutRegistration()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows has the registry.");

        new WindowsDefaultApp(_software, Executable).Refresh();

        Assert.Null(Read($@"Classes\{WindowsDefaultApp.ProgId}\shell\open\command", null));
    }

    private string? Read(string path, string? name)
    {
        using var key = Registry.CurrentUser.OpenSubKey($@"{_software}\{path}");
        return key?.GetValue(name) as string;
    }

    private string[] Names(string path)
    {
        using var key = Registry.CurrentUser.OpenSubKey($@"{_software}\{path}");
        return key?.GetValueNames() ?? [];
    }

    private void Write(string path, string name, string value)
    {
        using var key = Registry.CurrentUser.CreateSubKey($@"{_software}\{path}");
        key.SetValue(name, value);
    }
}
