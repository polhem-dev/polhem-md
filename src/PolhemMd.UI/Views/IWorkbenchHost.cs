using PolhemMd.GitHub;

namespace PolhemMd.Views;

/// <summary>
/// What holds a <see cref="DocumentWorkbench"/> gives it of its own: a window on the desktop, the page in the browser.
/// Dialogs show over the host, and the host does what only it can, such as bring itself to the front.
/// </summary>
internal interface IWorkbenchHost : IDialogHost
{
    /// <summary>Asks which GitHub repository to open, or returns <see langword="null"/> when none was picked.</summary>
    Task<GitHubRepository?> PickRepositoryAsync();

    /// <summary>Brings the host to the front, as when a document it shows is asked for from elsewhere.</summary>
    void Activate();

    /// <summary>
    /// Called with the workbench's title whenever the document shown, its unsaved changes or the workspace change: the
    /// document's name, marked while it has unsaved changes, and the workspace's name.
    /// </summary>
    void OnTitleChanged(string title);
}
