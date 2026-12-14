using Avalonia.Platform.Storage;
using PolhemMd.Documents;
using PolhemMd.Settings;

namespace PolhemMd.Views;

/// <summary>
/// What holds a <see cref="DocumentView"/>: a document window on the desktop, the main view on a phone or in the browser.
/// </summary>
internal interface IDocumentFrame : IDialogHost
{
    /// <summary>The session the frame belongs to.</summary>
    AppSessionBase AppSession { get; }

    /// <summary>Whether documents are read or edited.</summary>
    DocumentMode Mode { get; }

    /// <summary>The document shown, which the menus and the toolbar act on.</summary>
    DocumentView ActiveDocument { get; }

    /// <summary>The folder, repository or Drive folder beside the documents.</summary>
    FolderSidebar Sidebar { get; }

    /// <summary>Whether the frame is wide enough to keep a document's table of contents pinned beside it.</summary>
    bool CanPinOutline { get; }

    /// <summary>Whether the frame is wide enough to show the preview beside the editor.</summary>
    bool CanSplitPreview { get; }

    /// <summary>
    /// Whether the frame shows the button that puts the preview beside the editor itself, so the view leaves out its own.
    /// </summary>
    bool ShowsSplitButton { get; }

    /// <summary>Whether a view with no document shows the welcome, with the ways to open one.</summary>
    bool OffersWelcome { get; }

    /// <summary>Opens and saves files the user picks.</summary>
    IStorageProvider StorageProvider { get; }

    /// <summary>Switches between reading and editing, and remembers the choice.</summary>
    void SetMode(DocumentMode mode);

    /// <summary>
    /// Switches between reading and editing; with <paramref name="remember"/> unset, as when a document asks for the mode
    /// it opens in, the mode new frames open in stays as it was.
    /// </summary>
    void SetMode(DocumentMode mode, bool remember);

    /// <summary>Shows a document that is open in the frame.</summary>
    void ShowTab(DocumentView view);

    /// <summary>Brings the frame in front of the user.</summary>
    void Activate();

    /// <summary>Lays the frame out now, so a measurement that follows sees the change.</summary>
    void UpdateLayout();

    /// <summary>Shows the name, unsaved changes and status of a document where the frame shows them.</summary>
    void ShowDocumentState(DocumentView view);

    /// <summary>Opens a file in this frame, as a preview or kept open.</summary>
    Task OpenFileHereAsync(string path, bool preview);

    /// <summary>Asks for a file to open.</summary>
    Task OpenAsync();

    /// <summary>Asks for a folder to open beside the documents.</summary>
    Task OpenFolderAsync();

    /// <summary>Asks for a GitHub repository to open beside the documents.</summary>
    Task OpenGitHubRepositoryAsync();

    /// <summary>
    /// Shows Google's picker for a folder, which also connects Google Drive when it is not connected yet, and opens the
    /// folder picked beside the documents.
    /// </summary>
    Task OpenDriveFolderAsync();

    /// <summary>Selects the document in the sidebar when it is one of the files of the folder, repository or Drive folder shown.</summary>
    void HighlightInSidebar(MarkdownDocument document);

    /// <summary>Called by the document shown once it shows or hides its preview, so the menus follow it.</summary>
    void OnSplitPreviewChanged();

    /// <summary>Called by a view once it shows another document.</summary>
    void OnDocumentShown(DocumentView view);

    /// <summary>Called by a view once its document has a file, or another after Save As.</summary>
    void OnDocumentSaved(DocumentView view, string path);

    /// <summary>Called by a view before another document takes its place, so the conversation goes with it.</summary>
    void OnDocumentReplacing(DocumentView view, string? path);

    /// <summary>Closes the view's tab or page, as its own Discard asks once it has no changes left.</summary>
    Task CloseDocumentAsync(DocumentView view);
}
