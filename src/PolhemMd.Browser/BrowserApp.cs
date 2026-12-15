using System.Globalization;
using System.Runtime.InteropServices.JavaScript;
using Avalonia.Threading;
using PolhemMd.Credentials;

namespace PolhemMd;

/// <summary>
/// The app in the browser, which names the document shown in the browser's tab, says whether the browser writes a
/// picked file back in place, keeps the keys in the site's storage while the user lets it, connects GitHub with a
/// pasted token and Google Drive in a popup, does not let the assistant read web pages, and reads
/// images as a web page may.
/// </summary>
internal sealed partial class BrowserApp : SingleViewApp
{
    /// <inheritdoc/>
    protected override void ShowTitle(string title) => SetTitle($"{title} - Polhem MD");

    /// <inheritdoc/>
    protected override bool GitHubByToken => true;

    /// <inheritdoc/>
    protected override bool KeepsUnsavedTexts => true;

    /// <inheritdoc/>
    protected override bool PickedFilesWritable => CanSaveInPlace();

    /// <inheritdoc/>
    protected override bool ReadsWebPages => false;

    /// <inheritdoc/>
    protected override bool ReadsImagesAsWebPage => true;

    /// <summary>The fonts the page serves, which a language switched to downloads its CJK font from.</summary>
    internal DownloadedFonts? Fonts { get; init; }

    /// <inheritdoc/>
    protected override Task PrepareLanguageAsync(CultureInfo culture) => Fonts?.EnsureAsync(culture) ?? Task.CompletedTask;

    /// <summary>
    /// Whether leaving the page would lose changes, which <c>main.js</c> asks before the page unloads
    /// (polhem-dev/polhem-md#302); none before the app has started.
    /// </summary>
    [JSExport]
    internal static bool HasChangesToLose() =>
        Current is BrowserApp app && ((AppSessionBase?)app.WorkbenchSession ?? app.Session)?.HasChangesToLose() == true;

    /// <inheritdoc/>
    public override void OnFrameworkInitializationCompleted()
    {
        base.OnFrameworkInitializationCompleted();
        // The page's loading screen goes once the first view is laid out and drawn (polhem-dev/polhem-md#303).
        Dispatcher.UIThread.Post(AppStarted, DispatcherPriority.Background);
    }

    [JSImport("appStarted", "main.js")]
    private static partial void AppStarted();

    [JSImport("canSaveInPlace", "main.js")]
    private static partial bool CanSaveInPlace();

    /// <inheritdoc/>
    protected override ICredentialStore CreateCredentialStore() => new SiteCredentialStore(BrowserData.Instance);

    /// <summary>The page's address, which the callback page of the Google sign-in is found under.</summary>
    public required Uri PageAddress { get; init; }

    /// <inheritdoc/>
    protected override GoogleDrive.IDriveSignIn? CreateDriveSignIn(HttpClient http) =>
        new GoogleDrive.WebDriveSignIn(
            new Uri(PageAddress, "_content/Polhem.OAuth2.Wasm/callback.html").AbsoluteUri,
            Polhem.OAuth2.Wasm.BrowserPopup.AuthenticateAsync,
            BrowserDrivePicker.PickAsync);

    [JSImport("setTitle", "main.js")]
    private static partial void SetTitle(string title);

    /// <summary>
    /// Sets the page's <c>lang</c> to the interface language, for the browser's offer to translate and for what reads
    /// the page aloud (polhem-dev/polhem-md#317).
    /// </summary>
    [JSImport("setLanguage", "main.js")]
    internal static partial void SetPageLanguage(string language);
}
