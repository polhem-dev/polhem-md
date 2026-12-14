using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.Folders;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd;

/// <summary>
/// The session of a front end that shows one <see cref="WorkbenchView"/>, the desktop layout over a whole page, as in a
/// wide browser window: every document opens in a tab of its workbench.
/// </summary>
/// <param name="settingsStore">Where the settings are kept.</param>
/// <param name="credentialStore">Where the credentials are kept.</param>
/// <param name="bookmarks">How folders and files are found again in a later run.</param>
/// <param name="driveSignIn">
/// Makes the way the front end asks Google for access to Drive over the session's HTTP client, or <see langword="null"/>
/// where it has none and Google Drive is not offered.
/// </param>
/// <param name="showTitle">Shows the workbench's title where the page has one, such as the browser's tab.</param>
internal sealed class WorkbenchSession(
    SettingsStore settingsStore,
    Task<ICredentialStore> credentialStore,
    IFolderBookmarks bookmarks,
    Func<HttpClient, GoogleDrive.IDriveSignIn?>? driveSignIn = null,
    Action<string>? showTitle = null)
    : AppSessionBase(settingsStore, credentialStore, bookmarks), IDisposable
{
    private WorkbenchView? _view;

    /// <inheritdoc/>
    public override bool BlankTabStartsOnWelcome => true;

    /// <summary>The view the session shows, once <see cref="Show"/> made it.</summary>
    public WorkbenchView View => _view ?? throw new InvalidOperationException("The session shows no view yet.");

    /// <summary>Makes the view the session shows, in the theme of the settings.</summary>
    public WorkbenchView Show()
    {
        ApplyTheme();
        _view = new WorkbenchView(this, showTitle);
        if (KeepsUnsavedTexts)
        {
            var workbench = _view.Workbench;
            Post(() => _ = workbench.RestoreUnsavedAsync(UnsavedDocuments.LoadAll()));
        }
        return _view;
    }

    /// <summary>Lets go of the view and the documents in its tabs.</summary>
    public void Dispose() => _view?.Dispose();

    /// <inheritdoc/>
    protected override GoogleDrive.IDriveSignIn? CreateDriveSignIn() => driveSignIn?.Invoke(Http);

    /// <inheritdoc/>
    protected override void Post(Action action) => Dispatcher.UIThread.Post(action);

    /// <inheritdoc/>
    protected override IEnumerable<DocumentView> AllDocuments() => _view?.Workbench.Tabs ?? [];

    /// <inheritdoc/>
    public override Task OpenRecentWorkspaceAsync(SavedWorkspace workspace, IDocumentFrame frame) => View.Workbench.OpenRecentWorkspaceAsync(workspace);

    /// <inheritdoc/>
    public override async Task OpenFileAsync(string path, IDocumentFrame? frame)
    {
        var fullPath = Path.GetFullPath(path);
        if (FindDocument(fullPath) is { } open)
        {
            open.IsPreview = false;
            Show(open);
            return;
        }
        await View.Workbench.OpenFromOutsideAsync(fullPath);
    }

    /// <inheritdoc/>
    public override Task OpenAddressAsync(Uri address, IDocumentFrame? frame, bool preview = false) =>
        OpenAddressInAsync(address, () => View.Workbench, preview);

    /// <inheritdoc/>
    public override void ShowSettings(IDialogHost? owner, SettingsPage? page = null) => View.ShowSettings(page);

    /// <inheritdoc/>
    public override void ShowConnection(IDialogHost? owner, ConnectionService service) => View.ShowConnection(service);

    /// <inheritdoc/>
    public override void OnSettingsChanged()
    {
        SaveSettings();
        ApplyTheme();
        View.Workbench.OnSettingsChanged();
    }
}
