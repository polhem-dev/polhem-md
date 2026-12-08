using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd;

/// <summary>
/// What the app's windows share: the settings, the credential store, and the list of open document windows, each with
/// its documents in tabs.
/// </summary>
internal sealed partial class AppSession(SettingsStore settingsStore, Task<ICredentialStore> credentialStore)
{
    private readonly List<DocumentWindow> _windows = [];
    private DocumentWindow? _lastActive;
    private SettingsWindow? _settingsWindow;

    public AppSettings Settings { get; } = settingsStore.Load();

    /// <summary>The credential store, found off the UI thread because the Linux keyring service may answer slowly.</summary>
    public Task<ICredentialStore> CredentialStore { get; } = credentialStore;

    public IReadOnlyList<DocumentWindow> Windows => _windows;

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

    private GitHub.GitHubSession? _gitHubSession;

    /// <summary>The user's sign-in to GitHub, made when first needed; tests may give their own.</summary>
    public GitHub.GitHubSession GitHubSession
    {
        get => _gitHubSession ??= new(CredentialStore, new GitHub.GitHubSignIn(Http, TimeProvider.System), TimeProvider.System);
        internal set => _gitHubSession = value;
    }

    /// <summary>Calls GitHub as the signed-in user.</summary>
    public GitHub.GitHubClient GitHubClient => new(Http, GitHubSession);

    private HttpClient? _gitHubImageHttp;

    /// <summary>
    /// The client that reads a GitHub file's images, made when first needed; tests put a fake one here. It follows no
    /// redirect itself, so <see cref="GitHub.GitHubImageReader"/> decides what goes with each one.
    /// </summary>
    internal HttpClient GitHubImageHttp
    {
        get => _gitHubImageHttp ??= new(new SocketsHttpHandler { AllowAutoRedirect = false }) { Timeout = System.Threading.Timeout.InfiniteTimeSpan };
        set => _gitHubImageHttp = value;
    }

    /// <summary>Reads a GitHub file's images, those in its own repository as the signed-in user.</summary>
    public GitHub.GitHubImageReader GitHubImages => new(GitHubImageHttp, GitHubSession);

    /// <summary>The changes of GitHub files not yet submitted, and the copies a conflict kept, beside the settings file.</summary>
    public GitHub.GitHubDraftStore GitHubDrafts { get; } = new(
        Path.Combine(Path.GetDirectoryName(settingsStore.Path) ?? ".", "GitHub Drafts"),
        Path.Combine(Path.GetDirectoryName(settingsStore.Path) ?? ".", "GitHub Backups"));

    private GoogleDrive.DriveSession? _driveSession;

    /// <summary>
    /// The app's connection to Google Drive, made when first needed; tests may give their own. A build without the
    /// client secret Google requires has a session that cannot connect.
    /// </summary>
    public GoogleDrive.DriveSession DriveSession
    {
        get => _driveSession ??= new(
            CredentialStore,
            GoogleDrive.DriveApp.ClientSecret is { } secret ? new GoogleDrive.DriveSignIn(Http, secret) : null,
            TimeProvider.System);
        internal set => _driveSession = value;
    }

    /// <summary>Calls Google Drive as the connected account.</summary>
    public GoogleDrive.DriveClient DriveClient => new(Http, DriveSession);

    /// <summary>Reads the images a Google Drive file shows by a relative path.</summary>
    public GoogleDrive.DriveImageReader DriveImages => new(DriveClient);

    /// <summary>The texts of Drive files read to search a Drive workspace, by revision, so a file is read once while it does not change.</summary>
    public GoogleDrive.DriveTextCache DriveTexts { get; } = new();

    /// <summary>The changes to Drive files not yet uploaded, and the copies a conflict kept, beside the settings file.</summary>
    public GoogleDrive.DriveDraftStore DriveDrafts { get; } = new(
        Path.Combine(Path.GetDirectoryName(settingsStore.Path) ?? ".", "Google Drive Drafts"),
        Path.Combine(Path.GetDirectoryName(settingsStore.Path) ?? ".", "Google Drive Backups"));

    public void SaveSettings() => settingsStore.Save(Settings);

    private Folders.FolderAccess? _folderAccess;

    /// <summary>Which folders beside the opened files the app may read, which matters in the App Sandbox.</summary>
    public Folders.FolderAccess FolderAccess => _folderAccess ??= new(Settings, SaveSettings);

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

    public void ApplyTheme()
    {
        if (Application.Current is { } app)
        {
            app.RequestedThemeVariant = Settings.Theme switch
            {
                ThemePreference.Light => ThemeVariant.Light,
                ThemePreference.Dark => ThemeVariant.Dark,
                _ => ThemeVariant.Default,
            };
        }
    }

    /// <summary>Opens a window with a new, empty document and no workspace.</summary>
    public DocumentWindow NewWindow()
    {
        var window = new DocumentWindow(this);
        Track(window);
        return window;
    }

    // Set while the app quits, when the windows close one by one but all of them are to open again in the next run.
    private bool _quitting;

    /// <summary>
    /// Opens the windows open when the app last quit, with their tabs, and returns whether there were any. The tabs fill
    /// in as their documents are read.
    /// </summary>
    public bool RestoreWindows()
    {
        var saved = Settings.OpenWindows.Where(IsWorthRestoring).ToList();
        foreach (var window in saved)
        {
            _ = NewWindow().RestoreAsync(window);
        }
        return saved.Count > 0;
    }

    /// <summary>Opens the windows open when the app last quit, and waits until their tabs are read; for tests.</summary>
    internal Task RestoreWindowsAsync()
    {
        // A copy, as opening the windows changes the list.
        List<SavedWindow> saved = [.. Settings.OpenWindows.Where(IsWorthRestoring)];
        return Task.WhenAll(saved.Select(w => NewWindow().RestoreAsync(w)));
    }

    private static bool IsWorthRestoring(SavedWindow window) => window.Tabs.Count > 0 || window.Workspace is not null;

    /// <summary>
    /// Keeps every window's tabs, as the app is about to quit, for the next run to open again. The windows that close
    /// while it quits are then not forgotten one by one.
    /// </summary>
    public void OnQuitting()
    {
        KeepTabs(_windows);
        _quitting = true;
        // A quit that a window stopped, to ask about its changes, leaves the app running; a window closed after that is
        // closed by the user, and forgotten.
        Dispatcher.UIThread.Post(() => _quitting = false, DispatcherPriority.Background);
    }

    /// <summary>
    /// Keeps the tabs of the windows left when the user closes one, so the closed one does not open again; the last
    /// window to close keeps its own, as the app quits with it.
    /// </summary>
    private void ForgetOrKeepTabs(DocumentWindow closed)
    {
        if (_quitting)
        {
            return;
        }
        KeepTabs(_windows.Count == 1 ? _windows : _windows.Where(w => w != closed));
    }

    private void KeepTabs(IEnumerable<DocumentWindow> windows)
    {
        Settings.OpenWindows = windows.Select(w => w.Save()).OfType<SavedWindow>().ToList();
        SaveSettings();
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
    internal static string? FindFolder(SavedWorkspace workspace)
    {
        var folder = workspace.Folder;
        if (workspace.Bookmark is { } bookmark && Folders.FolderBookmarks.Resolve(bookmark, out var isStale) is { } found)
        {
            folder = found;
            if (isStale)
            {
                workspace.Bookmark = Folders.FolderBookmarks.Create(found) ?? bookmark;
            }
        }
        return folder is not null && Directory.Exists(folder) ? folder : null;
    }

    /// <summary>
    /// Shows the tab that has the file open, in any window, and keeps it if it was the preview tab; or else opens it in a
    /// tab of its own of <paramref name="window"/>, or of the window used last when none is given, as
    /// <see cref="DocumentWindow.OpenFromOutsideAsync"/> does.
    /// </summary>
    public async Task OpenFileAsync(string path, DocumentWindow? window)
    {
        var fullPath = Path.GetFullPath(path);
        if (FindDocument(fullPath) is { } open)
        {
            open.IsPreview = false;
            Show(open);
            return;
        }
        var target = window ?? LastWindow ?? NewWindow();
        await target.OpenFromOutsideAsync(fullPath);
    }

    /// <summary>
    /// Opens the files the system hands the app, from its command line or, on macOS, from Finder, the Dock or
    /// <c>open</c>, each as <see cref="OpenFileAsync"/> does, and brings the window they opened in to the front. Paths
    /// that are not files are skipped.
    /// </summary>
    public async Task OpenFromSystemAsync(IEnumerable<string> paths)
    {
        var opened = false;
        foreach (var path in paths.Where(File.Exists))
        {
            await OpenFileAsync(path, null);
            opened = true;
        }
        if (opened)
        {
            LastWindow?.Activate();
        }
    }

    /// <summary>
    /// Opens the app's first windows: those open when it last quit, or else a new one, and the files on its command
    /// line.
    /// </summary>
    public Task StartAsync(IEnumerable<string> args)
    {
        var files = args.Where(File.Exists).ToList();
        var last = MigrateLastWorkspace();
        if (!RestoreWindows() && files.Count == 0)
        {
            NewWindow();
        }
        if (last is not null && _windows.FirstOrDefault() is { Workspace: null } first)
        {
            // NOTE: macOS asks the user before a newly installed or updated app reads a protected folder such as the
            // Desktop, and the read waits for the answer. The folder is opened once the window is up, so the window
            // does not wait behind the question.
            Dispatcher.UIThread.Post(() => _ = first.OpenSavedWorkspaceAsync(last, quiet: true), DispatcherPriority.ApplicationIdle);
        }
        return OpenFromSystemAsync(files);
    }

    /// <summary>
    /// Opens the files the system hands the app while it runs. macOS hands over a file opened from Finder, the Dock or
    /// <c>open</c> this way, not on the command line.
    /// </summary>
    public Task OnActivatedAsync(ActivatedEventArgs e) =>
        e is FileActivatedEventArgs { Kind: ActivationKind.File } files
            ? OpenFromSystemAsync(files.Files.Select(StorageProviderExtensions.TryGetLocalPath).OfType<string>())
            : Task.CompletedTask;

    /// <summary>
    /// Shows the tab that has the web document open, in any window, or else opens it in <paramref name="window"/>: in the
    /// preview tab when <paramref name="preview"/> is set, as for a link in a document, and else in a tab of its own, as
    /// <see cref="DocumentWindow.OpenInTabAsync"/> says.
    /// </summary>
    public async Task OpenAddressAsync(Uri address, DocumentWindow? window, bool preview = false)
    {
        var file = Documents.RemoteAddress.ToFile(address);
        if (AllDocuments().FirstOrDefault(v => v.Document.Address == file) is { } open)
        {
            if (!preview)
            {
                open.IsPreview = false;
            }
            Show(open);
            return;
        }
        var target = window ?? LastWindow ?? NewWindow();
        await target.OpenInTabAsync(preview, view => view.LoadAddressAsync(file));
    }

    /// <summary>The window the user was in last, or <see langword="null"/> when there is none.</summary>
    private DocumentWindow? LastWindow => _lastActive is { } last && _windows.Contains(last) ? last : _windows.LastOrDefault();

    private IEnumerable<DocumentView> AllDocuments() => _windows.SelectMany(w => w.Tabs);

    /// <summary>The texts of the Google Drive files open in any window with changes not yet uploaded, by Drive ID.</summary>
    public IReadOnlyDictionary<string, string> UnsavedDriveTexts()
    {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var view in AllDocuments())
        {
            if (view.Document.Drive is { } drive && view.Document.IsDirty)
            {
                texts[drive.File.Id] = view.Document.Text;
            }
        }
        return texts;
    }

    /// <summary>The texts of the files open in any window with changes not yet saved, by full path.</summary>
    public IReadOnlyDictionary<string, string> UnsavedTexts()
    {
        var texts = new Dictionary<string, string>(OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase);
        foreach (var view in AllDocuments())
        {
            if (view.DocumentPath is { } path && view.Document.IsDirty)
            {
                texts[Path.GetFullPath(path)] = view.Document.Text;
            }
        }
        return texts;
    }

    /// <summary>The tab that has the file open, in any window.</summary>
    public DocumentView? FindDocument(string fullPath) =>
        AllDocuments().FirstOrDefault(v => v.DocumentPath is { } p && PathsEqual(p, fullPath));

    /// <summary>The tab that has the GitHub file open to edit, in any window.</summary>
    public DocumentView? FindDocument(GitHub.GitHubFile file) =>
        AllDocuments().FirstOrDefault(v => v.Document.GitHub?.File == file);

    /// <summary>The tab that has the Google Drive file open, in any window.</summary>
    public DocumentView? FindDriveDocument(string fileId) =>
        AllDocuments().FirstOrDefault(v => v.Document.Drive?.File.Id == fileId);

    /// <summary>Shows the tab that has the Google Drive file open, in any window, and returns whether there is one.</summary>
    public bool ShowOpenDriveDocument(string fileId) => Show(FindDriveDocument(fileId));

    /// <summary>The window with a tab that has the file open.</summary>
    public DocumentWindow? FindWindow(string fullPath) => FindDocument(fullPath)?.HostWindow;

    /// <summary>Shows the tab that has the file open, in any window, and returns whether there is one.</summary>
    public bool ShowOpenDocument(string fullPath) => Show(FindDocument(fullPath));

    /// <summary>Shows the tab that has the GitHub file open, in any window, and returns whether there is one.</summary>
    public bool ShowOpenDocument(GitHub.GitHubFile file) => Show(FindDocument(file));

    private static bool Show(DocumentView? view)
    {
        if (view is null)
        {
            return false;
        }
        view.HostWindow.ShowTab(view);
        view.HostWindow.Activate();
        return true;
    }

    /// <summary>Shows the settings window, on <paramref name="page"/> when one is given.</summary>
    public void ShowSettings(Avalonia.Controls.Window? owner, SettingsPage? page = null)
    {
        if (_settingsWindow is not null)
        {
            if (page is { } shown)
            {
                _settingsWindow.SelectPage(shown);
            }
            _settingsWindow.Activate();
            return;
        }
        _settingsWindow = new SettingsWindow(this);
        if (page is { } first)
        {
            _settingsWindow.SelectPage(first);
        }
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        if (owner is not null)
        {
            _settingsWindow.Show(owner);
        }
        else
        {
            _settingsWindow.Show();
        }
    }

    /// <summary>Shows the settings at a service's card on the Connections page, where it is connected again.</summary>
    public void ShowConnection(Avalonia.Controls.Window? owner, ConnectionService service)
    {
        ShowSettings(owner, SettingsPage.Connections);
        _settingsWindow?.Connections.Open(service);
    }

    /// <summary>Disconnects GitHub, and offers GitHub's page where the app's access can be taken back.</summary>
    /// <param name="owner">The window the message about it shows over.</param>
    public async Task SignOutOfGitHubAsync(Avalonia.Controls.Window owner)
    {
        await GitHubSession.SignOutAsync();
        var choice = await MessageDialog.ShowAsync(
            owner,
            Loc.T(nameof(Strings.GitHub_SignedOutTitle)),
            Loc.T(nameof(Strings.GitHub_SignedOutMessage)),
            Loc.T(nameof(Strings.GitHub_OpenSettings)),
            Loc.T(nameof(Strings.Action_OK)));
        if (choice == 0)
        {
            await owner.Launcher.LaunchUriAsync(GitHub.GitHubApp.AuthorizationsPage);
        }
    }

    /// <summary>
    /// Connects Google Drive in the browser, as the user asked on the Connections page or with a command that picks from
    /// Drive, and reads the account once connected. Returns how the authorization ended.
    /// </summary>
    /// <param name="pick">What Google's picker offers after the consent, if it shows.</param>
    public async Task<GoogleDrive.DriveAuthorization> ConnectDriveAsync(GoogleDrive.DrivePick pick)
    {
        var authorization = await DriveSession.AuthorizeAsync(pick);
        if (authorization.Status == GoogleDrive.DriveAuthorizationStatus.Authorized)
        {
            try
            {
                if (await DriveClient.AccountAsync(CancellationToken.None) is { } account)
                {
                    await DriveSession.SetAccountAsync(account);
                }
            }
            catch (GoogleDrive.DriveException)
            {
                // The connection works without the account's name; the card shows it without one.
            }
        }
        return authorization;
    }

    /// <summary>
    /// Disconnects Google Drive on this computer, and offers the Google Account page where the app's access can be taken
    /// back, which signs every computer out.
    /// </summary>
    /// <param name="owner">The window the message about it shows over.</param>
    public async Task DisconnectDriveAsync(Avalonia.Controls.Window owner)
    {
        await DriveSession.DisconnectAsync();
        var choice = await MessageDialog.ShowAsync(
            owner,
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
    /// <param name="owner">The window the message shows over.</param>
    public void NoteAiOnDriveDocument(Avalonia.Controls.Window owner)
    {
        if (Settings.DriveAiNoticeShown)
        {
            return;
        }
        Settings.DriveAiNoticeShown = true;
        SaveSettings();
        Dispatcher.UIThread.Post(() => _ = MessageDialog.ShowAsync(
            owner,
            Loc.T(nameof(Strings.Drive_AiNoticeTitle)),
            Loc.T(nameof(Strings.Drive_AiNoticeMessage)),
            Loc.T(nameof(Strings.Action_OK))));
    }

    /// <summary>Raised when a window or a tab opens or closes, or what a tab shows changes; the Window menus follow it.</summary>
    public event EventHandler? DocumentsChanged;

    /// <summary>Called by a window when one of its tabs opened, closed or shows something else.</summary>
    internal void OnDocumentsChanged() => DocumentsChanged?.Invoke(this, EventArgs.Empty);

    /// <summary>Called by the settings window after the settings changed.</summary>
    public void OnSettingsChanged()
    {
        SaveSettings();
        ApplyTheme();
        foreach (var window in _windows)
        {
            window.OnSettingsChanged();
        }
    }

    private void Track(DocumentWindow window)
    {
        _windows.Add(window);
        _lastActive = window;
        window.Activated += (_, _) => _lastActive = window;
        window.Closed += (_, _) =>
        {
            ForgetOrKeepTabs(window);
            _windows.Remove(window);
            OnDocumentsChanged();
        };
        // Cascade new windows a little, so one does not hide the other exactly.
        if (_windows.Count > 1 && _windows[^2] is { } previous)
        {
            window.WindowStartupLocation = Avalonia.Controls.WindowStartupLocation.Manual;
            window.Position = previous.Position + new PixelPoint(28, 28);
        }
        window.Show();
        OnDocumentsChanged();
    }

    /// <summary>Compares paths as the file system does: case-insensitively on Windows and macOS.</summary>
    public static bool PathsEqual(string a, string b) =>
        string.Equals(a, b, OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
}
