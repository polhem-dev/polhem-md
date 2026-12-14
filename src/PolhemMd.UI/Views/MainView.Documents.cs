using Avalonia.Controls;
using Avalonia.Platform.Storage;
using PolhemMd.Documents;
using PolhemMd.Folders;
using PolhemMd.GitHub;
using PolhemMd.GoogleDrive;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Workspaces;

namespace PolhemMd.Views;

/// <summary>
/// The single-view UI as the frame of the documents it reads: each on a <see cref="DocumentPage"/> of its own, read
/// for now, with the table of contents on the reader's rail.
/// </summary>
internal sealed partial class MainView : IDocumentFrame, IDisposable
{
    // NOTE: the views only ask the frame's sidebar for the files included in an AI request, and the single view has
    // no sidebar yet, so this one is never shown and lists nothing.
    private readonly FolderSidebar _sidebar = new();
    private DocumentView? _lastView;

    AppSessionBase IDocumentFrame.AppSession => _appSession;

    /// <inheritdoc/>
    public void Dispose()
    {
        foreach (var page in _pages.NavigationStack.OfType<DocumentPage>())
        {
            page.View.Dispose();
        }
        _sidebar.Dispose();
    }

    /// <summary>How wide the main view is at least when it shows the preview beside the editor.</summary>
    internal const double WideWidth = 720;

    /// <summary>Whether the document page showing reads its document or edits it; Read when no document page shows.</summary>
    public DocumentMode Mode => (_pages.CurrentPage as DocumentPage)?.Mode ?? DocumentMode.Read;

    /// <summary>Whether the main view is wide enough for the editor and the preview side by side, as on a tablet.</summary>
    internal bool IsWide => Bounds.Width >= WideWidth;

    /// <summary>The document on the page showing, or else the one shown last.</summary>
    public DocumentView ActiveDocument =>
        (_pages.CurrentPage as DocumentPage)?.View ?? _lastView ?? throw new InvalidOperationException("No document was shown.");

    FolderSidebar IDocumentFrame.Sidebar => _sidebar;

    /// <summary>A page is too narrow to keep the table of contents beside the text, so it slides out from the rail.</summary>
    bool IDocumentFrame.CanPinOutline => false;

    /// <summary>Home offers what to open, so a page waiting for its document shows nothing else.</summary>
    bool IDocumentFrame.OffersWelcome => false;

    bool IDocumentFrame.CanSplitPreview => IsWide;

    /// <summary>The document page has the split button in its top bar.</summary>
    bool IDocumentFrame.ShowsSplitButton => true;

    IStorageProvider IDocumentFrame.StorageProvider =>
        TopLevel.GetTopLevel(this)?.StorageProvider ?? throw new InvalidOperationException("The main view is not shown.");

    void IDocumentFrame.SetMode(DocumentMode mode) => (_pages.CurrentPage as DocumentPage)?.SetMode(mode);

    /// <summary>Each document page keeps its own mode, so there is no choice to remember for the next one.</summary>
    void IDocumentFrame.SetMode(DocumentMode mode, bool remember) => (_pages.CurrentPage as DocumentPage)?.SetMode(mode);

    void IDocumentFrame.ShowTab(DocumentView view)
    {
        // Each document has its page, which shows it already.
    }

    void IDocumentFrame.Activate()
    {
        // The main view is the whole app, always in front.
    }

    void IDocumentFrame.ShowDocumentState(DocumentView view) => PageOf(view)?.ShowState();

    Task IDocumentFrame.OpenFileHereAsync(string path, bool preview) => OpenLocalFileAsync(path);

    Task IDocumentFrame.OpenAsync() => OpenFileAsync();

    Task IDocumentFrame.OpenGitHubRepositoryAsync() => ShowRepositoriesAsync();

    Task IDocumentFrame.OpenFolderAsync() => OpenFolderAsync();

    Task IDocumentFrame.OpenDriveFolderAsync() => OpenDriveFolderAsync();

    void IDocumentFrame.HighlightInSidebar(MarkdownDocument document)
    {
        // There is no sidebar to highlight it in.
    }

    void IDocumentFrame.OnSplitPreviewChanged() => (_pages.CurrentPage as DocumentPage)?.ShowState();

    void IDocumentFrame.OnDocumentShown(DocumentView view)
    {
        Remember(view);
        PageOf(view)?.OnDocumentShown();
    }

    void IDocumentFrame.OnDocumentSaved(DocumentView view, string path)
    {
        Remember(view);
        PageOf(view)?.OnDocumentSaved(path);
    }

    void IDocumentFrame.OnDocumentReplacing(DocumentView view, string? path) => PageOf(view)?.OnDocumentReplacing(path);

    /// <summary>Asks for a Markdown file and opens it.</summary>
    internal async Task OpenFileAsync()
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
        {
            return;
        }
        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Loc.T(nameof(Strings.Picker_Open)),
            FileTypeFilter = [DocumentView.MarkdownFiles, FilePickerFileTypes.All],
        });
        if (files.Count == 0)
        {
            return;
        }
        if (await _appSession.PathOfPickedAsync(files[0]) is { } path)
        {
            await OpenLocalFileAsync(path);
        }
        else
        {
            // A file the system hands over without a path, as Android's Storage Access Framework does, is read through it.
            await OpenStoredFileAsync(await StorageItemFile.CreateAsync(files[0], _appSession.PickedFilesWritable));
        }
    }

    /// <summary>Opens a file handed over without a path on a page of its own. Returns whether it could be read.</summary>
    internal Task<bool> OpenStoredFileAsync(IStoredFile file, string? label = null) =>
        ShowDocumentAsync(label ?? file.Name, view => view.LoadStoredAsync(file));

    /// <summary>Asks for a web address and opens the document there.</summary>
    internal async Task OpenAddressAsync()
    {
        if (await this.AskAddressAsync(null) is { } address)
        {
            await OpenAddressAsync(address);
        }
    }

    /// <summary>Opens the Markdown document at a web address on a page of its own.</summary>
    internal Task OpenAddressAsync(Uri address) =>
        ShowDocumentAsync(RemoteAddress.DisplayName(address), view => view.LoadAddressAsync(RemoteAddress.ToFile(address)));

    /// <summary>Opens a file on this computer on a page of its own.</summary>
    internal Task OpenLocalFileAsync(string path) => ShowDocumentAsync(Path.GetFileName(path), view => view.LoadFileAsync(path));

    /// <summary>Opens a file of the workspace on a page of its own.</summary>
    internal Task OpenWorkspaceFileAsync(WorkspaceListing listing, FolderEntry file) => listing.Workspace switch
    {
        RepositoryWorkspace repository => ShowDocumentAsync(
            file.Name,
            view => view.OpenGitHubFileAsync(new GitHubFile(repository.Repository.Owner, repository.Repository.Name, repository.Branch, file.FullPath)),
            string.Equals(repository.Repository.DefaultBranch, repository.Branch, StringComparison.Ordinal)),
        DriveWorkspace => ShowDocumentAsync(file.Name, view => view.OpenDriveFileAsync(file.FullPath)),
        StoredFolderWorkspace { Files: var files } when files.TryGetValue(file.FullPath, out var stored) =>
            ShowDocumentAsync(file.Name, view => view.LoadStoredAsync(stored)),
        _ => OpenLocalFileAsync(file.FullPath),
    };

    /// <summary>
    /// Opens a document of the recent list, shown there by <paramref name="label"/>. A file that is gone, or a GitHub or
    /// Drive file that is not found any more, is said so and taken off the list.
    /// </summary>
    internal async Task OpenRecentDocumentAsync(RecentDocument recent, string label)
    {
        if (recent.DriveFileId is { } fileId)
        {
            if (await ShowDocumentAsync(label, view => view.OpenDriveFileAsync(fileId)) == DriveFailure.NotFound)
            {
                _appSession.ForgetRecent(recent);
            }
        }
        else if (recent.GitHubFile is { } file)
        {
            if (await ShowDocumentAsync(label, view => view.OpenGitHubFileAsync(file), recent.OnDefaultBranch) == GitHubFailure.NotFound)
            {
                _appSession.ForgetRecent(recent);
            }
        }
        else if (recent.StoredBookmark is { } bookmark)
        {
            await OpenRecentStoredFileAsync(recent, bookmark, label);
        }
        else if (recent.Address is { } address)
        {
            await OpenAddressAsync(address);
        }
        else if (recent.Path is not null)
        {
            var path = _appSession.FindFile(recent);
            // The view says why a file cannot be read; one that is gone leaves the list too.
            var gone = !File.Exists(path);
            await OpenLocalFileAsync(path);
            if (gone)
            {
                _appSession.ForgetRecent(recent);
            }
        }
    }

    /// <summary>
    /// Opens a file handed over without a path again by its bookmark. The system cannot tell a file that is gone from one
    /// it cannot reach now, so either way it leaves the list and is picked again.
    /// </summary>
    private async Task OpenRecentStoredFileAsync(RecentDocument recent, string bookmark, string label)
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is { } storage && await StorageItemFile.OpenAsync(storage, bookmark, _appSession.PickedFilesWritable, recent.StoredName) is { } stored)
        {
            // The view says why the file cannot be read.
            if (!await OpenStoredFileAsync(stored, label))
            {
                _appSession.ForgetRecent(recent);
            }
            return;
        }
        _appSession.ForgetRecent(recent);
        await this.ShowMessageAsync(
            Loc.T(nameof(Strings.Dialog_CannotOpenTitle)),
            Loc.F(nameof(Strings.Document_StoredGone), recent.StoredName ?? label),
            Loc.T(nameof(Strings.Action_OK)));
    }

    /// <summary>
    /// Shows a page for a document and reads it there. A document that could not be read, which the view said, takes its
    /// page away again.
    /// </summary>
    /// <param name="name">The name the page shows until the document is read.</param>
    /// <param name="read">Reads the document into the page's view.</param>
    /// <param name="onDefaultBranch">Whether a GitHub file is on its repository's default branch.</param>
    private async Task ShowDocumentAsync(string name, Func<DocumentView, Task> read, bool onDefaultBranch = false) =>
        await ShowDocumentAsync(
            name,
            async view =>
            {
                await read(view);
                return true;
            },
            onDefaultBranch);

    /// <summary>
    /// Shows a page for a document and reads it there, as the other overload does, and gives back what the reading
    /// said.
    /// </summary>
    /// <param name="name">The name the page shows until the document is read.</param>
    /// <param name="read">Reads the document into the page's view.</param>
    /// <param name="onDefaultBranch">Whether a GitHub file is on its repository's default branch.</param>
    /// <returns>What <paramref name="read"/> gave back, such as why the file could not be read.</returns>
    private async Task<T> ShowDocumentAsync<T>(string name, Func<DocumentView, Task<T>> read, bool onDefaultBranch = false)
    {
        var page = new DocumentPage(this, _appSession, name) { OnDefaultBranch = onDefaultBranch };
        _lastView = page.View;
        await _pages.PushAsync(page);
        var result = await read(page.View);
        if (page.View.IsBlank && ReferenceEquals(_pages.CurrentPage, page))
        {
            await _pages.PopAsync();
        }
        else
        {
            page.ShowState();
        }
        return result;
    }

    /// <summary>Shows the document's name on its page, and puts it at the top of the recent list.</summary>
    private void Remember(DocumentView view)
    {
        var page = PageOf(view);
        page?.ShowState();
        _appSession.RememberRecent(view.Document, page?.OnDefaultBranch == true);
    }

    /// <summary>Lays the document pages out again when the main view becomes wide enough for two columns, or too narrow.</summary>
    private void OnWidthChanged(bool wasWide)
    {
        if (wasWide == IsWide)
        {
            return;
        }
        foreach (var page in _pages.NavigationStack.OfType<DocumentPage>())
        {
            page.OnWidthChanged();
        }
    }

    /// <summary>Opens the texts kept in an earlier run, each on a page of its own (polhem-dev/polhem-md#304).</summary>
    internal async Task RestoreUnsavedAsync(IReadOnlyList<UnsavedText> kept)
    {
        foreach (var text in kept)
        {
            await ShowDocumentAsync(text.Name ?? Loc.T(nameof(Strings.Document_Untitled)), async view =>
            {
                await view.RestoreUnsavedAsync(text);
                return true;
            });
        }
    }

    /// <inheritdoc/>
    async Task IDocumentFrame.CloseDocumentAsync(DocumentView view)
    {
        if (PageOf(view) is { } page && ReferenceEquals(_pages.CurrentPage, page))
        {
            await _pages.PopAsync();
        }
    }

    private DocumentPage? PageOf(DocumentView view) => _pages.NavigationStack.OfType<DocumentPage>().FirstOrDefault(p => p.View == view);
}
