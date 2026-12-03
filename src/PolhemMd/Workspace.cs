using Avalonia;
using Avalonia.Styling;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd;

/// <summary>
/// What the app's windows share: the settings, the credential store, and the list of open document windows, one
/// document to a window.
/// </summary>
internal sealed class Workspace(SettingsStore settingsStore, Task<ICredentialStore> credentialStore)
{
    private readonly List<DocumentWindow> _windows = [];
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

    /// <summary>The changes of GitHub files not yet submitted, and the copies a conflict kept, beside the settings file.</summary>
    public GitHub.GitHubDraftStore GitHubDrafts { get; } = new(
        Path.Combine(Path.GetDirectoryName(settingsStore.Path) ?? ".", "GitHub Drafts"),
        Path.Combine(Path.GetDirectoryName(settingsStore.Path) ?? ".", "GitHub Backups"));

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

    /// <summary>Opens a window with a new, empty document, showing the last folder in its sidebar.</summary>
    public DocumentWindow NewWindow()
    {
        var window = new DocumentWindow(this);
        Track(window);
        if (Settings.LastFolder is not null)
        {
            // NOTE: macOS asks the user before a newly installed or updated app reads a protected folder such as the
            // Desktop, and the read waits for the answer. The folder is found and shown once the window is up, so the
            // window does not wait behind the question.
            Dispatcher.UIThread.Post(
                () =>
                {
                    if (window.Sidebar.Folder is null && FindLastFolder() is { } folder && Directory.Exists(folder))
                    {
                        window.ShowFolder(folder);
                    }
                },
                DispatcherPriority.ApplicationIdle);
        }
        return window;
    }

    private bool _lastFolderFound;

    /// <summary>Keeps the folder opened in the sidebar, with its bookmark, for a new window to show again.</summary>
    public void RememberFolder(string folder)
    {
        Settings.LastFolder = folder;
        Settings.LastFolderBookmark = Folders.FolderBookmarks.Create(folder);
        _lastFolderFound = true;
    }

    /// <summary>
    /// The last folder, found through its bookmark once a run, where the folder is now. A folder kept before bookmarks
    /// were, or whose bookmark no longer finds it, is looked for at its path and given a new bookmark.
    /// </summary>
    private string? FindLastFolder()
    {
        if (_lastFolderFound)
        {
            return Settings.LastFolder;
        }
        _lastFolderFound = true;
        var bookmark = Settings.LastFolderBookmark;
        var folder = Settings.LastFolder;
        var needsBookmark = true;
        if (bookmark is not null && Folders.FolderBookmarks.Resolve(bookmark, out var isStale) is { } found)
        {
            folder = found;
            needsBookmark = isStale;
        }
        if (folder is null || !Directory.Exists(folder))
        {
            return folder;
        }
        if (needsBookmark)
        {
            bookmark = Folders.FolderBookmarks.Create(folder) ?? bookmark;
        }
        if (folder != Settings.LastFolder || bookmark != Settings.LastFolderBookmark)
        {
            Settings.LastFolder = folder;
            Settings.LastFolderBookmark = bookmark;
            SaveSettings();
        }
        return folder;
    }

    /// <summary>
    /// Brings forward the window that has the file open, or opens it in <paramref name="current"/> when that window
    /// holds only an empty, untouched document, or else in a new window.
    /// </summary>
    public async Task OpenFileAsync(string path, DocumentWindow? current)
    {
        var fullPath = Path.GetFullPath(path);
        if (FindWindow(fullPath) is { } open)
        {
            open.Activate();
            return;
        }
        var target = current is { ActiveDocument.IsBlank: true } ? current : NewWindow();
        await target.ActiveDocument.LoadFileAsync(fullPath);
    }

    /// <summary>
    /// Brings forward the window that shows the web document, or opens it in <paramref name="current"/> when that window
    /// holds an empty document or another web document, which a new one may take the place of as in a browser, or else
    /// in a new window.
    /// </summary>
    public async Task OpenAddressAsync(Uri address, DocumentWindow? current)
    {
        var file = Documents.RemoteAddress.ToFile(address);
        if (_windows.FirstOrDefault(w => w.ActiveDocument.Document.Address == file) is { } open)
        {
            open.Activate();
            return;
        }
        var target = current is { ActiveDocument.IsBlank: true } or { ActiveDocument.Document.IsReadOnly: true } ? current : NewWindow();
        await target.ActiveDocument.LoadAddressAsync(file);
    }

    public DocumentWindow? FindWindow(string fullPath) =>
        _windows.FirstOrDefault(w => w.ActiveDocument.DocumentPath is { } p && PathsEqual(p, fullPath));

    /// <summary>The window that has the GitHub file open to edit, if any.</summary>
    public DocumentWindow? FindWindow(GitHub.GitHubFile file) =>
        _windows.FirstOrDefault(w => w.ActiveDocument.Document.GitHub?.File == file);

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
        window.Closed += (_, _) => _windows.Remove(window);
        // Cascade new windows a little, so one does not hide the other exactly.
        if (_windows.Count > 1 && _windows[^2] is { } previous)
        {
            window.WindowStartupLocation = Avalonia.Controls.WindowStartupLocation.Manual;
            window.Position = previous.Position + new PixelPoint(28, 28);
        }
        window.Show();
    }

    /// <summary>Compares paths as the file system does: case-insensitively on Windows and macOS.</summary>
    public static bool PathsEqual(string a, string b) =>
        string.Equals(a, b, OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
}
