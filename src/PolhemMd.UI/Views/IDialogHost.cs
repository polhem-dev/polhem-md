using Avalonia.Platform.Storage;
using PolhemMd.GitHub;

namespace PolhemMd.Views;

/// <summary>
/// Where the shared views ask the user something and open links: a window on the desktop, the main view on a phone or in
/// the browser. Find the one a control is in with <see cref="DialogHostExtensions.FindDialogHost"/>.
/// </summary>
internal interface IDialogHost
{
    /// <summary>Opens links and files with the system.</summary>
    ILauncher Launcher { get; }

    /// <summary>
    /// Shows a message with buttons and waits for the answer. Returns the index of the button chosen, or -1 when the
    /// message was closed without one.
    /// </summary>
    Task<int> ShowMessageAsync(string title, string message, params string[] buttons);

    /// <summary>
    /// Asks for the commit message and the branch to submit a GitHub file's changes to. Returns <see langword="null"/>
    /// when the user cancels.
    /// </summary>
    Task<(string Message, string Branch)?> ShowGitHubSubmitAsync(GitHubFile file, GitHubSubmitPlan plan);
}
