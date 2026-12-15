using System.Globalization;
using PolhemMd.Credentials;
using PolhemMd.Folders;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd;

/// <summary>
/// The session the shared views work with: the state of <see cref="AppState"/>, and what each front end does its own way
/// with the documents it shows, such as finding an open one or opening another.
/// </summary>
internal abstract partial class AppSessionBase(SettingsStore settingsStore, Task<ICredentialStore> credentialStore, IFolderBookmarks bookmarks)
    : AppState(settingsStore, credentialStore, bookmarks)
{
    /// <summary>
    /// The origin of the web page the app runs in, which a local model server must allow before it answers the page
    /// (polhem-dev/polhem-md#244); outside a browser, none.
    /// </summary>
    public string? PageOrigin { get; init; }

    /// <summary>Gives the app the light or dark theme the settings ask for, or the system's.</summary>
    public void ApplyTheme()
    {
        if (Avalonia.Application.Current is { } app)
        {
            app.RequestedThemeVariant = Settings.Theme switch
            {
                ThemePreference.Light => Avalonia.Styling.ThemeVariant.Light,
                ThemePreference.Dark => Avalonia.Styling.ThemeVariant.Dark,
                _ => Avalonia.Styling.ThemeVariant.Default,
            };
        }
    }

    /// <summary>
    /// Whether a file the system's picker hands over without a path can be written back in place. A browser without the
    /// File System Access API cannot: saving such a file downloads a new one.
    /// </summary>
    public bool PickedFilesWritable { get; init; } = true;

    /// <summary>
    /// The path of a file or folder the user picked, where it can be read by its path, with the app's access to it
    /// started where the system asks for that.
    /// </summary>
    public virtual Task<string?> PathOfPickedAsync(Avalonia.Platform.Storage.IStorageItem item) =>
        Task.FromResult(Avalonia.Platform.Storage.StorageProviderExtensions.TryGetLocalPath(item));

    /// <summary>
    /// Opens a workspace of the recent list in the frame, in place of its own. A folder that is gone, or a Drive folder
    /// Drive no longer has, is said so and taken off the list.
    /// </summary>
    public abstract Task OpenRecentWorkspaceAsync(SavedWorkspace workspace, IDocumentFrame frame);

    /// <summary>
    /// Shows the view that has the file open, and keeps it if it was a preview; or else opens it in
    /// <paramref name="frame"/>, or in the frame used last when none is given.
    /// </summary>
    public abstract Task OpenFileAsync(string path, IDocumentFrame? frame);

    /// <summary>
    /// Shows the view that has the web document open, or else opens it in <paramref name="frame"/>: as a preview when
    /// <paramref name="preview"/> is set, as for a link in a document.
    /// </summary>
    public abstract Task OpenAddressAsync(Uri address, IDocumentFrame? frame, bool preview = false);

    /// <summary>Shows the settings, on <paramref name="page"/> when one is given.</summary>
    /// <param name="owner">Where the settings were asked for, if anywhere.</param>
    /// <param name="page">The page to show.</param>
    public abstract void ShowSettings(IDialogHost? owner, SettingsPage? page = null);

    /// <summary>Called after the settings changed: they are saved and every open document follows them.</summary>
    public abstract void OnSettingsChanged();

    /// <summary>Shows the settings at a service's card on the Connections page, where it is connected again.</summary>
    /// <param name="owner">Where the settings were asked for, if anywhere.</param>
    /// <param name="service">The service to show.</param>
    public abstract void ShowConnection(IDialogHost? owner, ConnectionService service);

    /// <summary>
    /// Whether GitHub connects with a personal access token the user pastes, in place of the device flow, whose endpoints
    /// a web page cannot call (polhem-dev/polhem-md#243).
    /// </summary>
    public bool GitHubByToken { get; init; }

    /// <summary>
    /// Whether the text of a document that nothing writes or keeps, a new document or a picked file the app cannot write
    /// back, is kept as it is typed and opened again in the next run. A web page needs it, as a reload or a closed tab
    /// loses that text without the app's question (polhem-dev/polhem-md#304).
    /// </summary>
    public bool KeepsUnsavedTexts { get; init; }

    /// <summary>
    /// Whether a blank tab starts on a page of its own: the welcome over the whole tab, with New Document and Open File,
    /// and no editor or document tools until a document is started or opened. The sidebar then offers the workspaces and
    /// web addresses alone. The web app's wide layout does, as it has no menu bar (polhem-dev/polhem-md#310).
    /// </summary>
    public virtual bool BlankTabStartsOnWelcome => false;

    /// <summary>
    /// Whether the assistant may read a web page the user names. A web page cannot: most sites do not let another
    /// site's page fetch them (polhem-dev/polhem-md#245).
    /// </summary>
    public bool ReadsWebPages { get; init; } = true;

    /// <summary>
    /// Whether images are read as a web page reads them: only from a site that lets another site's page read it. The
    /// web app does, and reads a GitHub workflow badge, which GitHub does not let it read, from where
    /// <see cref="Documents.WorkflowBadge"/> says (polhem-dev/polhem-md#351).
    /// </summary>
    public bool ReadsImagesAsWebPage { get; init; }

    /// <summary>
    /// Gets ready for an interface language before the interface switches to it. The web app downloads the language's
    /// font there: text laid out before its font arrives keeps its boxes (polhem-dev/polhem-md#323).
    /// </summary>
    public Func<CultureInfo, Task> PrepareLanguageAsync { get; init; } = _ => Task.CompletedTask;

    /// <summary>
    /// Whether the app has a menu bar, which holds what the toolbars leave out, such as exporting. Without one, as in the
    /// browser and on a phone, the toolbars offer it (polhem-dev/polhem-md#245).
    /// </summary>
    public virtual bool HasMenuBar => false;

    /// <summary>Disconnects GitHub, and offers GitHub's page where the app's access can be taken back.</summary>
    /// <param name="owner">Where the message about it shows.</param>
    public async Task SignOutOfGitHubAsync(IDialogHost owner)
    {
        await GitHubSession.SignOutAsync();
        var choice = await owner.ShowMessageAsync(
            Loc.T(nameof(Strings.GitHub_SignedOutTitle)),
            Loc.T(GitHubByToken ? nameof(Strings.GitHub_SignedOutTokenMessage) : nameof(Strings.GitHub_SignedOutMessage)),
            Loc.T(nameof(Strings.GitHub_OpenSettings)),
            Loc.T(nameof(Strings.Action_OK)));
        if (choice == 0)
        {
            await owner.Launcher.LaunchUriAsync(GitHubByToken ? GitHub.GitHubApp.TokensPage : GitHub.GitHubApp.AuthorizationsPage);
        }
    }

    /// <summary>
    /// Disconnects Google Drive on this computer, and offers the Google Account page where the app's access can be taken
    /// back, which signs every computer out.
    /// </summary>
    /// <param name="owner">Where the message about it shows.</param>
    public async Task DisconnectDriveAsync(IDialogHost owner)
    {
        await DriveSession.DisconnectAsync();
        var choice = await owner.ShowMessageAsync(
            Loc.T(nameof(Strings.Drive_DisconnectedTitle)),
            Loc.T(nameof(Strings.Drive_DisconnectedMessage)),
            Loc.T(nameof(Strings.Drive_OpenGoogleAccount)),
            Loc.T(nameof(Strings.Action_OK)));
        if (choice == 0)
        {
            await owner.Launcher.LaunchUriAsync(GoogleDrive.DriveApp.PermissionsPage);
        }
    }

    /// <summary>
    /// Tells the user once, the first time AI is used on a Google Drive document, that its content goes to the model
    /// they set up. The request is not held back; the message shows beside it.
    /// </summary>
    /// <param name="owner">Where the message shows.</param>
    public void NoteAiOnDriveDocument(IDialogHost owner)
    {
        if (Settings.DriveAiNoticeShown)
        {
            return;
        }
        Settings.DriveAiNoticeShown = true;
        SaveSettings();
        Post(() => _ = owner.ShowMessageAsync(
            Loc.T(nameof(Strings.Drive_AiNoticeTitle)),
            Loc.T(nameof(Strings.Drive_AiNoticeMessage)),
            Loc.T(nameof(Strings.Action_OK))));
    }
}
