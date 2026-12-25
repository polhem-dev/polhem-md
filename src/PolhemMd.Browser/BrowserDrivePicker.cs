using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices.JavaScript;
using PolhemMd.GoogleDrive;

namespace PolhemMd;

/// <summary>
/// Google Picker on the app's page, which <c>main.js</c> shows, because the sign-in service's popup comes back without one
/// (polhem-dev/polhem-md#242). Safari shows it in the popup instead, as <see cref="PicksInPopup"/> says.
/// </summary>
internal static partial class BrowserDrivePicker
{
    private const string KeyName = "DRIVE_PICKER_API_KEY";

    // The Google Cloud project number, so the files picked are granted to Polhem MD's drive.file access.
    private const string AppId = "342233969311";

    private static readonly string? s_key = typeof(BrowserDrivePicker).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(a => a.Key == KeyName)?.Value;

    /// <summary>The IDs the user picked, or <see langword="null"/> when they closed the picker.</summary>
    /// <exception cref="InvalidOperationException">The build carries no Picker key.</exception>
    /// <exception cref="JSException">Google Picker did not load.</exception>
    public static async Task<IReadOnlyList<string>?> PickAsync(string accessToken, DrivePick pick, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(s_key))
        {
            throw new InvalidOperationException("This build of Polhem MD has no Google Picker key.");
        }
        var ids = await PickFromDrive(accessToken, s_key, AppId, pick.ToName(), CultureInfo.CurrentUICulture.Name).WaitAsync(cancellationToken);
        return ids.Length == 0 ? null : ids.Split(',', StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>
    /// Whether the browser keeps Google's cookies from a picker on this page, so that the picker has to show in the popup
    /// of the sign-in (polhem-dev/polhem-md#400).
    /// </summary>
    [JSImport("picksInPopup", "main.js")]
    public static partial bool PicksInPopup();

    [JSImport("pickFromDrive", "main.js")]
    private static partial Task<string> PickFromDrive(string token, string developerKey, string appId, string pick, string locale);
}
