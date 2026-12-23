using System.Globalization;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using PolhemMd.Credentials;
using PolhemMd.Folders;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Theme;

namespace PolhemMd;

/// <summary>
/// The app on a phone, a tablet or in the browser: one <see cref="Views.MainView"/> over the whole screen, or with
/// <see cref="WideLayout"/> the desktop layout in a <see cref="Views.WorkbenchView"/>, with the user's settings. A front
/// end derives from it where it keeps credentials or bookmarks its own way.
/// </summary>
internal class SingleViewApp : Application
{
    /// <summary>
    /// Whether the app shows the desktop layout rather than the single-view UI, as a wide browser window does. It is
    /// chosen once, when the app starts.
    /// </summary>
    public bool WideLayout { get; init; }

    /// <summary>The origin of the web page the app runs in, such as <c>https://md.polhem.dev</c>; outside a browser, none.</summary>
    public string? PageOrigin { get; init; }

    /// <summary>The session of the single-view UI, once the app has started without <see cref="WideLayout"/>.</summary>
    public SingleViewSession? Session { get; private set; }

    /// <summary>The session of the desktop layout, once the app has started with <see cref="WideLayout"/>.</summary>
    public WorkbenchSession? WorkbenchSession { get; private set; }

    public override void Initialize() => AppTheme.AddTo(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is ISingleViewApplicationLifetime lifetime)
        {
            lifetime.MainView = Start();
        }
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Starts the session in the language of the settings and returns the view it shows.</summary>
    internal Avalonia.Controls.Control Start()
    {
        if (WideLayout)
        {
            WorkbenchSession = new WorkbenchSession(CreateSettingsStore(), Task.Run(CreateCredentialStore), CreateBookmarks(), CreateDriveSignIn, ShowTitle) { KeepsUnsavedTexts = KeepsUnsavedTexts, PickedFilesWritable = PickedFilesWritable, PageOrigin = PageOrigin, ReadsWebPages = ReadsWebPages, ReadsImagesAsWebPage = ReadsImagesAsWebPage, PrepareLanguageAsync = PrepareLanguageAsync, OffersUpdates = false };
            UseOwnSessions(WorkbenchSession);
            // The language is set before any text is shown, so the first page is drawn in it.
            Loc.SetCulture(Loc.Resolve(WorkbenchSession.Settings.Language));
            return WorkbenchSession.Show();
        }
        Session = new SingleViewSession(CreateSettingsStore(), Task.Run(CreateCredentialStore), CreateBookmarks(), CreateDriveSignIn) { KeepsUnsavedTexts = KeepsUnsavedTexts, PickedFilesWritable = PickedFilesWritable, PageOrigin = PageOrigin, ReadsWebPages = ReadsWebPages, ReadsImagesAsWebPage = ReadsImagesAsWebPage, PrepareLanguageAsync = PrepareLanguageAsync, OffersUpdates = false };
        UseOwnSessions(Session);
        Loc.SetCulture(Loc.Resolve(Session.Settings.Language));
        return Session.Show();
    }

    /// <summary>Whether the text nothing writes or keeps is kept for the next run; see <see cref="AppSessionBase.KeepsUnsavedTexts"/>.</summary>
    protected virtual bool KeepsUnsavedTexts => false;

    /// <summary>Whether a file the picker hands over without a path can be written back in place; see <see cref="AppSessionBase.PickedFilesWritable"/>.</summary>
    protected virtual bool PickedFilesWritable => true;

    /// <summary>Whether the assistant may read a web page the user names; see <see cref="AppSessionBase.ReadsWebPages"/>.</summary>
    protected virtual bool ReadsWebPages => true;

    /// <summary>Whether images are read as a web page reads them; see <see cref="AppSessionBase.ReadsImagesAsWebPage"/>.</summary>
    protected virtual bool ReadsImagesAsWebPage => false;

    /// <summary>Gets ready for an interface language before the interface switches to it; see <see cref="AppSessionBase.PrepareLanguageAsync"/>.</summary>
    protected virtual Task PrepareLanguageAsync(CultureInfo culture) => Task.CompletedTask;

    /// <summary>Shows the title of the desktop layout where the front end has a place for it; nowhere, unless it has.</summary>
    protected virtual void ShowTitle(string title)
    {
    }

    /// <summary>Where the settings are kept; the user's settings file, unless a front end keeps them elsewhere.</summary>
    protected virtual SettingsStore CreateSettingsStore() => SettingsStore.ForCurrentUser();

    /// <summary>Where the credentials are kept; in memory, for the run only, unless a front end keeps them its own way.</summary>
    protected virtual ICredentialStore CreateCredentialStore() => new InMemoryCredentialStore();

    /// <summary>How folders and files are found again in a later run; by path alone, unless a front end has a way.</summary>
    protected virtual IFolderBookmarks CreateBookmarks() => NoFolderBookmarks.Instance;

    /// <summary>The front end's own way to sign in to GitHub; <see langword="null"/>, for the device flow, unless it has one.</summary>
    protected virtual GitHub.IGitHubSession? CreateGitHubSession() => null;

    /// <summary>
    /// The front end's own connection to Google Drive; <see langword="null"/>, for one that keeps its tokens in the
    /// credential store, unless it has one.
    /// </summary>
    /// <param name="credentials">The session's credential store.</param>
    protected virtual GoogleDrive.IDriveSession? CreateDriveSession(Task<ICredentialStore> credentials) => null;

    private void UseOwnSessions(AppSessionBase session)
    {
        if (CreateGitHubSession() is { } gitHub)
        {
            session.GitHubSession = gitHub;
        }
        if (CreateDriveSession(session.CredentialStore) is { } drive)
        {
            session.DriveSession = drive;
        }
    }

    /// <summary>
    /// How the front end asks Google for access to Drive, over the session's HTTP client; none, which leaves Google Drive
    /// out, unless a front end has a way.
    /// </summary>
    protected virtual GoogleDrive.IDriveSignIn? CreateDriveSignIn(HttpClient http) => null;
}
