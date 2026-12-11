using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using PolhemMd.Credentials;
using PolhemMd.Folders;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Theme;

namespace PolhemMd;

/// <summary>
/// The app on a phone, a tablet or in the browser: one <see cref="Views.MainView"/> over the whole screen, with the
/// user's settings. A front end derives from it where it keeps credentials or bookmarks its own way.
/// </summary>
internal class SingleViewApp : Application
{
    /// <summary>The session, once the app has started.</summary>
    public SingleViewSession? Session { get; private set; }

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
    internal Views.MainView Start()
    {
        Session = new SingleViewSession(CreateSettingsStore(), Task.Run(CreateCredentialStore), CreateBookmarks(), CreateDriveSignIn);
        // The language is set before any text is shown, so the first page is drawn in it.
        Loc.SetCulture(Loc.Resolve(Session.Settings.Language));
        return Session.Show();
    }

    /// <summary>Where the settings are kept; the user's settings file, unless a front end keeps them elsewhere.</summary>
    protected virtual SettingsStore CreateSettingsStore() => SettingsStore.ForCurrentUser();

    /// <summary>Where the credentials are kept; in memory, for the run only, unless a front end keeps them its own way.</summary>
    protected virtual ICredentialStore CreateCredentialStore() => new InMemoryCredentialStore();

    /// <summary>How folders and files are found again in a later run; by path alone, unless a front end has a way.</summary>
    protected virtual IFolderBookmarks CreateBookmarks() => NoFolderBookmarks.Instance;

    /// <summary>
    /// How the front end asks Google for access to Drive, over the session's HTTP client; none, which leaves Google Drive
    /// out, unless a front end has a way.
    /// </summary>
    protected virtual GoogleDrive.IDriveSignIn? CreateDriveSignIn(HttpClient http) => null;
}
