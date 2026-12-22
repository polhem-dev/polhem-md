using PolhemMd.Credentials;
using PolhemMd.Folders;
using PolhemMd.Settings;

namespace PolhemMd;

/// <summary>
/// What the app keeps while it runs, apart from how it shows it: the settings, the credential store, the connections to
/// the AI services, GitHub and Google Drive, the recent documents and workspaces, and the update checks.
/// </summary>
/// <remarks>
/// Each front end derives its session from this, adding what it shows: the desktop app its windows.
/// </remarks>
internal abstract partial class AppState(SettingsStore settingsStore, Task<ICredentialStore> credentialStore, IFolderBookmarks bookmarks)
{
    /// <summary>Remembers folders and files so a later run finds them, where the system keeps such records.</summary>
    internal IFolderBookmarks Bookmarks { get; } = bookmarks;

    /// <summary>
    /// Makes the sign-in to Google Drive this front end uses, or returns <see langword="null"/> when this build cannot
    /// connect to Drive.
    /// </summary>
    protected abstract GoogleDrive.IDriveSignIn? CreateDriveSignIn();

    /// <summary>Runs an action on the thread the user interface runs on.</summary>
    protected abstract void Post(Action action);

    public AppSettings Settings { get; } = settingsStore.Load();

    /// <summary>The credential store, found off the UI thread because the Linux keyring service may answer slowly.</summary>
    public Task<ICredentialStore> CredentialStore { get; } = credentialStore;

    /// <summary>The documents' conversations, kept in a folder beside the settings file.</summary>
    public AI.ChatHistoryStore ChatHistory { get; } =
        new(Path.Combine(Path.GetDirectoryName(settingsStore.Path) ?? ".", "Chats"));

    /// <summary>Which parts of the saved documents the AI wrote, kept in a folder beside the settings file.</summary>
    public AI.AiTextStore AiText { get; } =
        new(Path.Combine(Path.GetDirectoryName(settingsStore.Path) ?? ".", "AI Text"));

    /// <summary>Makes the client for a model and its API key; tests put a scripted model here.</summary>
    internal Func<ModelSettings, string?, Microsoft.Extensions.AI.IChatClient> CreateChatClient { get; set; } = AI.ChatClientFactory.Create;

    private HttpClient? _http;

    /// <summary>The client that reads documents from the web, made when first needed; tests put a fake one here.</summary>
    internal HttpClient Http
    {
        get => _http ??= Documents.RemoteDocumentLoader.CreateClient();
        set => _http = value;
    }

    private GitHub.IGitHubSession? _gitHubSession;

    /// <summary>
    /// The user's sign-in to GitHub: with the device flow, made when first needed, unless a front end or a test gives its
    /// own.
    /// </summary>
    public GitHub.IGitHubSession GitHubSession
    {
        get => _gitHubSession ??= new GitHub.GitHubSession(CredentialStore, new GitHub.GitHubSignIn(Http, TimeProvider.System), TimeProvider.System);
        internal set => _gitHubSession = value;
    }

    /// <summary>Calls GitHub as the signed-in user.</summary>
    public GitHub.GitHubClient GitHubClient => new(Http, GitHubSession);

    private HttpClient? _gitHubImageHttp;

    /// <summary>
    /// The client that reads a GitHub file's images, made when first needed; tests put a fake one here. It follows no
    /// redirect itself, so <see cref="GitHub.GitHubImageReader"/> decides what goes with each one. In the browser,
    /// <c>fetch</c> hides a redirect it does not follow, so an image behind one is not read there.
    /// </summary>
    internal HttpClient GitHubImageHttp
    {
        get => _gitHubImageHttp ??= new(OperatingSystem.IsBrowser()
            ? new HttpClientHandler { AllowAutoRedirect = false }
            : new SocketsHttpHandler { AllowAutoRedirect = false }) { Timeout = System.Threading.Timeout.InfiniteTimeSpan };
        set => _gitHubImageHttp = value;
    }

    /// <summary>Reads a GitHub file's images, those in its own repository as the signed-in user.</summary>
    public GitHub.GitHubImageReader GitHubImages => new(GitHubImageHttp, GitHubSession);

    /// <summary>The changes of GitHub files not yet submitted, and the copies a conflict kept, beside the settings file.</summary>
    public GitHub.GitHubDraftStore GitHubDrafts { get; } = new(
        Path.Combine(Path.GetDirectoryName(settingsStore.Path) ?? ".", "GitHub Drafts"),
        Path.Combine(Path.GetDirectoryName(settingsStore.Path) ?? ".", "GitHub Backups"));

    /// <summary>The changes to Drive files not yet uploaded, and the copies a conflict kept, beside the settings file.</summary>
    public GoogleDrive.DriveDraftStore DriveDrafts { get; } = new(
        Path.Combine(Path.GetDirectoryName(settingsStore.Path) ?? ".", "Google Drive Drafts"),
        Path.Combine(Path.GetDirectoryName(settingsStore.Path) ?? ".", "Google Drive Backups"));

    /// <summary>
    /// The text of the documents nothing else writes or keeps, beside the settings file, which the web app keeps so a
    /// reload does not lose it (polhem-dev/polhem-md#304).
    /// </summary>
    public Documents.UnsavedTextStore UnsavedDocuments { get; } = new(Path.Combine(Path.GetDirectoryName(settingsStore.Path) ?? ".", "Unsaved Documents"));

    public void SaveSettings() => settingsStore.Save(Settings);

    private Folders.FolderAccess? _folderAccess;

    /// <summary>Which folders beside the opened files the app may read, which matters in the App Sandbox.</summary>
    public Folders.FolderAccess FolderAccess => _folderAccess ??= new(Settings, Bookmarks, SaveSettings);

    /// <summary>Connects a model with its API key from the credential store.</summary>
    public async Task<Microsoft.Extensions.AI.IChatClient> ConnectAsync(ModelSettings model)
    {
        string? key = null;
        try
        {
            var store = await CredentialStore;
            // WARNING: reading the macOS Keychain can wait for the user to allow it in a system dialog, so it is never
            // done on the UI thread, which would hold back every window until the dialog is answered.
            key = await Task.Run(() => store.Get(model.CredentialAccount));
        }
        catch (CredentialStoreException)
        {
            // Without its key the request fails with the service's own message, which the app shows.
        }
        return CreateChatClient(model, key);
    }

    /// <summary>
    /// Reads the folder and the repository that versions before workspaces kept for every window into the recent
    /// workspaces, and stops keeping them that way (polhem-dev/polhem-md#138). Returns the one the first window opens:
    /// the folder, or else the repository; <see langword="null"/> when there was neither.
    /// </summary>
    internal SavedWorkspace? MigrateLastWorkspace()
    {
        SavedWorkspace? repository = null;
        SavedWorkspace? folder = null;
        if (Settings.LastGitHubRepository?.Split('/') is [var owner, var name])
        {
            repository = new SavedWorkspace { Owner = owner, Repository = name, Branch = Settings.LastGitHubBranch };
            RecentWorkspaceList.Add(Settings.RecentWorkspaces, repository);
        }
        if (Settings.LastFolder is { } path)
        {
            folder = new SavedWorkspace { Folder = path, Bookmark = Settings.LastFolderBookmark };
            RecentWorkspaceList.Add(Settings.RecentWorkspaces, folder);
        }
        if (repository is null && folder is null && Settings.LastGitHubRepository is null)
        {
            return null;
        }
        Settings.LastFolder = null;
        Settings.LastFolderBookmark = null;
        Settings.LastGitHubRepository = null;
        Settings.LastGitHubBranch = null;
        SaveSettings();
        return folder ?? repository;
    }

    /// <summary>
    /// Where the folder is now: found through its bookmark, which also gives a sandboxed app its access again, or at its
    /// path. The bookmark is renewed when stale. Returns <see langword="null"/> when the folder is gone.
    /// </summary>
    internal string? FindFolder(SavedWorkspace workspace)
    {
        var folder = workspace.Folder;
        if (workspace.Bookmark is { } bookmark && Bookmarks.Resolve(bookmark, out var isStale) is { } found)
        {
            folder = found;
            if (isStale)
            {
                workspace.Bookmark = Bookmarks.Create(found) ?? bookmark;
            }
        }
        return folder is not null && Directory.Exists(folder) ? folder : null;
    }
}
