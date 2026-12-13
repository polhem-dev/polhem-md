using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace PolhemMd.GoogleDrive;

/// <summary>Polhem MD's OAuth client in Google Cloud, which the app connects to Google Drive through.</summary>
/// <remarks>
/// Google requires the client secret of a Desktop app client for the code exchange and for every refresh
/// (polhem-dev/polhem-md#157), and treats it as not confidential in an installed app. It is still kept out of the
/// repository: a release build takes it from the <c>POLHEM_MD_GOOGLE_CLIENT_SECRET</c> property, which the release
/// workflow sets from an Actions secret, and a development build reads the environment variable of the same name.
/// </remarks>
[SuppressMessage("Minor Code Smell", "S1075:URIs should not be hardcoded", Justification = "Google's fixed addresses.")]
internal static class DriveApp
{
    /// <summary>The OAuth client's ID, which is public.</summary>
    public const string ClientId = "342233969311-r1flebakpp0mqdnvvh1is5r94htbi5c2.apps.googleusercontent.com";

    /// <summary>The ID of the iOS OAuth client, which is public and has no secret.</summary>
    public const string IosClientId = "342233969311-9d8742dpvk83akalfrk671en9rtb9k5b.apps.googleusercontent.com";

    /// <summary>
    /// The ID of the Web application OAuth client of the app in the browser, which is public and whose secret the app
    /// never uses.
    /// </summary>
    public const string WebClientId = "342233969311-lcfks2v67lkvockbsap2qm02qnah0mnm.apps.googleusercontent.com";

    /// <summary>
    /// The URI scheme Google registers for a mobile client: its ID with the parts in reverse order, such as
    /// <c>com.googleusercontent.apps.123-abc</c> for <c>123-abc.apps.googleusercontent.com</c>.
    /// </summary>
    public static string ReversedClientScheme(string clientId) =>
        string.Join('.', clientId.Split('.').Reverse());

    /// <summary>The only scope the app asks for: the files the user picked or the app created.</summary>
    public const string Scope = "https://www.googleapis.com/auth/drive.file";

    /// <summary>The account the tokens are kept under in the credential store.</summary>
    public const string CredentialAccount = "google-drive";

    /// <summary>The name of the build property and of the environment variable that carry the client secret.</summary>
    public const string ClientSecretName = "POLHEM_MD_GOOGLE_CLIENT_SECRET";

    /// <summary>The loopback address Google sends the user back to; port 0 takes a free port for each authorization.</summary>
    public const string RedirectUri = "http://127.0.0.1:0/callback";

    /// <summary>The MIME type Drive gives a file uploaded with the .md extension, which the picker shows.</summary>
    public const string MarkdownMimeType = "text/markdown";

    /// <summary>The MIME type of a folder on Drive.</summary>
    public const string FolderMimeType = "application/vnd.google-apps.folder";

    /// <summary>
    /// The ID Drive takes for the root of the account's My Drive, where a new folder goes when the user did not pick
    /// where.
    /// </summary>
    public const string RootFolderId = "root";

    public static Uri Api { get; } = new("https://www.googleapis.com/drive/v3/");

    public static Uri UploadApi { get; } = new("https://www.googleapis.com/upload/drive/v3/");

    /// <summary>Where the user sees and removes the apps that may reach their Google Account.</summary>
    public static Uri PermissionsPage { get; } = new("https://myaccount.google.com/connections");

    /// <summary>
    /// The client secret this build carries, or else the one in the environment; <see langword="null"/> when there is
    /// neither, and the app cannot connect to Google Drive.
    /// </summary>
    public static string? ClientSecret { get; } = FindClientSecret();

    private static string? FindClientSecret()
    {
        var built = typeof(DriveApp).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == ClientSecretName)?.Value;
        var secret = string.IsNullOrWhiteSpace(built) ? Environment.GetEnvironmentVariable(ClientSecretName) : built;
        return string.IsNullOrWhiteSpace(secret) ? null : secret.Trim();
    }
}
