using System.Globalization;
using System.Runtime.InteropServices.JavaScript;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.SignIn;

namespace PolhemMd;

/// <summary>
/// The app in the browser, which names the document shown in the browser's tab, says whether the browser writes a
/// picked file back in place, keeps the keys in the site's storage while the user lets it, connects GitHub
/// and Google Drive in a popup, does not let the assistant read web pages, and reads
/// images as a web page may.
/// </summary>
internal sealed partial class BrowserApp : SingleViewApp
{
    /// <inheritdoc/>
    protected override void ShowTitle(string title) => SetTitle($"{title} - Polhem MD");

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
    protected override ICredentialStore CreateCredentialStore()
    {
        var store = new SiteCredentialStore(BrowserData.Instance);
        // Up to 0.9.0 the user pasted a personal access token here, which nothing uses now.
        store.Remove(GitHub.GitHubApp.CredentialAccount);
        store.KeepsSecretsChanged += (_, _) => KeepChanged();
        return store;
    }

    private GitHub.GitHubWebSession? _gitHub;
    private GoogleDrive.DriveWebSession? _drive;

    private void KeepChanged()
    {
        _ = _gitHub?.KeepChangedAsync();
        _ = _drive?.KeepChangedAsync();
    }

    /// <inheritdoc/>
    protected override GitHub.IGitHubSession CreateGitHubSession()
    {
        _gitHub = new GitHub.GitHubWebSession(BrowserSignIn.Create(WebSignInProvider.GitHub, PageAddress));
        _ = _gitHub.StartAsync();
        return _gitHub;
    }

    /// <summary>The page's address, which the callback page of the sign-ins is found under.</summary>
    public required Uri PageAddress { get; init; }

    /// <inheritdoc/>
    protected override GoogleDrive.IDriveSession CreateDriveSession(Task<ICredentialStore> credentials)
    {
        _drive = new GoogleDrive.DriveWebSession(
            BrowserSignIn.Create(WebSignInProvider.GoogleDrive, PageAddress),
            BrowserData.Instance,
            BrowserSignIn.Keeps,
            credentials,
            BrowserDrivePicker.PickAsync,
            BrowserDrivePicker.PicksInPopup());
        _ = _drive.StartAsync();
        return _drive;
    }

    [JSImport("setTitle", "main.js")]
    private static partial void SetTitle(string title);

    /// <summary>
    /// Sets the page's <c>lang</c> to the interface language, for the browser's offer to translate and for what reads
    /// the page aloud (polhem-dev/polhem-md#317).
    /// </summary>
    [JSImport("setLanguage", "main.js")]
    internal static partial void SetPageLanguage(string language);
}
