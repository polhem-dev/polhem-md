using Avalonia.Platform.Storage;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.Folders;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd;

/// <summary>
/// The session of a front end that shows one <see cref="MainView"/> and nothing else, as on a phone, a tablet or in the
/// browser: every document opens on a page of that view, and the settings are pages of it too.
/// </summary>
/// <param name="settingsStore">Where the settings are kept.</param>
/// <param name="credentialStore">Where the credentials are kept.</param>
/// <param name="bookmarks">How folders and files are found again in a later run.</param>
/// <param name="driveSignIn">
/// Makes the way the front end asks Google for access to Drive over the session's HTTP client, or <see langword="null"/>
/// where it has none and Google Drive is not offered.
/// </param>
internal sealed class SingleViewSession(
    SettingsStore settingsStore,
    Task<ICredentialStore> credentialStore,
    IFolderBookmarks bookmarks,
    Func<HttpClient, GoogleDrive.IDriveSignIn?>? driveSignIn = null)
    : AppSessionBase(settingsStore, credentialStore, bookmarks), IDisposable
{
    private MainView? _main;

    /// <summary>The view the session shows, once <see cref="Show"/> made it.</summary>
    public MainView Main => _main ?? throw new InvalidOperationException("The session shows no view yet.");

    /// <summary>Makes the view the session shows, in the language and theme of the settings.</summary>
    public MainView Show()
    {
        ApplyTheme();
        _main = new MainView(this);
        return _main;
    }

    /// <summary>Lets go of the view and the documents on its pages.</summary>
    public void Dispose() => _main?.Dispose();

    /// <inheritdoc/>
    /// <remarks>
    /// On iOS a picked item is read by its path only while the app holds its security-scoped access. The item's
    /// bookmark carries that access: resolving it starts the access, which the bookmarks keep while the app runs. Where
    /// the bookmarks resolve none, the item's path is taken as it is.
    /// </remarks>
    public override async Task<string?> PathOfPickedAsync(IStorageItem item) =>
        PathOfPicked(item is IStorageBookmarkItem { CanBookmark: true } bookmarkItem ? await bookmarkItem.SaveBookmarkAsync() : null, item.TryGetLocalPath());

    /// <summary>Where the item's bookmark resolves, or its own path where it has no bookmark the bookmarks resolve.</summary>
    internal string? PathOfPicked(string? bookmark, string? path) =>
        bookmark is not null && Bookmarks.Resolve(bookmark, out _) is { } resolved ? resolved : path;

    /// <inheritdoc/>
    protected override GoogleDrive.IDriveSignIn? CreateDriveSignIn() => driveSignIn?.Invoke(Http);

    /// <inheritdoc/>
    protected override void Post(Action action) => Dispatcher.UIThread.Post(action);

    private IEnumerable<DocumentView> Documents() =>
        _main?.Pages.NavigationStack.OfType<DocumentPage>().Select(p => p.View) ?? [];

    /// <inheritdoc/>
    public override DocumentView? FindDocument(string fullPath) =>
        Documents().FirstOrDefault(v => v.DocumentPath is { } p && FilePaths.AreEqual(p, fullPath));

    /// <inheritdoc/>
    public override DocumentView? FindDocument(GitHub.GitHubFile file) =>
        Documents().FirstOrDefault(v => v.Document.GitHub?.File == file);

    /// <inheritdoc/>
    public override Task OpenRecentWorkspaceAsync(SavedWorkspace workspace, IDocumentFrame frame) => Main.OpenRecentWorkspaceAsync(workspace);

    /// <inheritdoc/>
    public override Task OpenFileAsync(string path, IDocumentFrame? frame) => Main.OpenLocalFileAsync(path);

    /// <inheritdoc/>
    public override Task OpenAddressAsync(Uri address, IDocumentFrame? frame, bool preview = false) => Main.OpenAddressAsync(address);

    /// <inheritdoc/>
    public override void ShowSettings(IDialogHost? owner, SettingsPage? page = null) => _ = Main.ShowSettingsAsync(page);

    /// <inheritdoc/>
    public override void ShowConnection(IDialogHost? owner, ConnectionService service) => ShowSettings(owner, SettingsPage.Connections);

    /// <inheritdoc/>
    public override void OnSettingsChanged()
    {
        SaveSettings();
        ApplyTheme();
        foreach (var view in Documents())
        {
            view.OnSettingsChanged();
        }
    }
}
