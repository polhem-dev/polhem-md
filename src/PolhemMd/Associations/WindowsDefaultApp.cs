using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security;
using Microsoft.Win32;

namespace PolhemMd.Associations;

/// <summary>
/// Offers the app for Markdown files on Windows, which lets no app make itself the default: the user's choice is kept
/// in a key Windows protects, and an app that writes it has the choice reset. So the app registers itself for the
/// current user, which needs no administrator, and sends the user to the page of Windows Settings where they choose it.
/// </summary>
/// <param name="softwareKey">The current user's software key, <c>Software</c>; tests pass a key of their own.</param>
/// <param name="executable">The app's executable, which the registration starts.</param>
[SupportedOSPlatform("windows")]
internal sealed partial class WindowsDefaultApp(string softwareKey, string executable) : IDefaultAppRegistration
{
    internal const string ProgId = "PolhemMd.md";
    internal const string ApplicationName = "Polhem MD";
    private static readonly string[] s_extensions = [".md", ".markdown"];

    private string CapabilitiesKey => $@"{softwareKey}\{ApplicationName}\Capabilities";

    public Uri? SystemSettingsPage { get; } = new($"ms-settings:defaultapps?registeredAppUser={Uri.EscapeDataString(ApplicationName)}");

    /// <summary>The registration for the current user, or <see langword="null"/> when the executable is not known.</summary>
    public static WindowsDefaultApp? ForCurrentUser() =>
        DefaultApps.Executable() is { } executable ? new WindowsDefaultApp("Software", executable) : null;

    public bool IsDefault()
    {
        try
        {
            var fileExts = $@"{softwareKey}\Microsoft\Windows\CurrentVersion\Explorer\FileExts\{s_extensions[0]}";
            // NOTE: Windows 11 keeps the choice in the ProgId subkey of UserChoiceLatest since 24H2, and leaves the
            // UserChoice of before as it was, so the newer key must be read first. Seen on Windows 11 25H2.
            var choice = ReadProgId($@"{fileExts}\UserChoiceLatest\ProgId") ?? ReadProgId($@"{fileExts}\UserChoice");
            return string.Equals(choice, ProgId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(choice, $@"Applications\{Path.GetFileName(executable)}", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            return false;
        }
    }

    public DefaultAppResult MakeDefault()
    {
        try
        {
            Register();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            return DefaultAppResult.Failed;
        }
        return IsDefault() ? DefaultAppResult.Default : DefaultAppResult.ChooseInSystemSettings;
    }

    public void Refresh()
    {
        try
        {
            using var command = Registry.CurrentUser.OpenSubKey($@"{softwareKey}\Classes\{ProgId}\shell\open\command");
            if (command is not null && command.GetValue(null) as string != Command)
            {
                Register();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            // The registration keeps its old path; making the app the default again in the settings writes it anew.
            return;
        }
    }

    /// <summary>The command the registration starts the app with, for one file.</summary>
    internal string Command => $"\"{executable}\" \"%1\"";

    internal void Register()
    {
        using (var progId = Registry.CurrentUser.CreateSubKey($@"{softwareKey}\Classes\{ProgId}"))
        {
            progId.SetValue(null, "Markdown document");
            using var icon = progId.CreateSubKey("DefaultIcon");
            icon.SetValue(null, $"\"{executable}\",0");
            using var command = progId.CreateSubKey(@"shell\open\command");
            command.SetValue(null, Command);
        }
        using (var capabilities = Registry.CurrentUser.CreateSubKey(CapabilitiesKey))
        {
            capabilities.SetValue("ApplicationName", ApplicationName);
            capabilities.SetValue("ApplicationDescription", "Read and edit Markdown");
            using var associations = capabilities.CreateSubKey("FileAssociations");
            foreach (var extension in s_extensions)
            {
                associations.SetValue(extension, ProgId);
            }
        }
        foreach (var extension in s_extensions)
        {
            using var openWith = Registry.CurrentUser.CreateSubKey($@"{softwareKey}\Classes\{extension}\OpenWithProgids");
            openWith.SetValue(ProgId, Array.Empty<byte>(), RegistryValueKind.None);
        }
        using (var registered = Registry.CurrentUser.CreateSubKey($@"{softwareKey}\RegisteredApplications"))
        {
            registered.SetValue(ApplicationName, CapabilitiesKey);
        }
        SHChangeNotify(AssociationsChanged, 0, IntPtr.Zero, IntPtr.Zero);
    }

    private static string? ReadProgId(string path)
    {
        using var key = Registry.CurrentUser.OpenSubKey(path);
        return key?.GetValue("ProgId") as string;
    }

    private const int AssociationsChanged = 0x08000000;

    [LibraryImport("shell32.dll")]
    private static partial void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);
}
