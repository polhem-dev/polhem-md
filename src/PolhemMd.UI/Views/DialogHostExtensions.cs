using Avalonia;
using Avalonia.VisualTree;
using PolhemMd.GitHub;

namespace PolhemMd.Views;

/// <summary>Finds the <see cref="IDialogHost"/> a control is shown in, and asks the user through it.</summary>
internal static class DialogHostExtensions
{
    /// <summary>
    /// The nearest <see cref="IDialogHost"/> among the control and the controls it is in, or <see langword="null"/>
    /// while the control is not shown.
    /// </summary>
    public static IDialogHost? FindDialogHost(this Visual visual) =>
        visual as IDialogHost ?? visual.GetVisualAncestors().OfType<IDialogHost>().FirstOrDefault();

    /// <summary>
    /// Shows a message with buttons and returns the index of the button picked. The first button is the default
    /// (Enter); Escape or closing the message picks the last.
    /// </summary>
    public static Task<int> ShowMessageAsync(this IDialogHost host, string title, string message, params string[] buttons) =>
        host.ShowAsync(MessageDialog.Create(title, message, buttons));

    /// <summary>Asks for the name of something to create; see <see cref="NameDialog.Create"/>.</summary>
    public static Task<string?> AskNameAsync(this IDialogHost host, string titleKey, string hintKey, string createKey, string emptyKey) =>
        host.ShowAsync(NameDialog.Create(titleKey, hintKey, createKey, emptyKey));

    /// <summary>Asks for the web address of a document to open; see <see cref="UrlDialog.Create"/>.</summary>
    public static Task<Uri?> AskAddressAsync(this IDialogHost host, string? suggestion) =>
        host.ShowAsync(UrlDialog.Create(suggestion));

    /// <summary>
    /// Asks for the commit message and the branch to submit a GitHub file's changes to. Returns <see langword="null"/>
    /// when the user cancels.
    /// </summary>
    public static Task<(string Message, string Branch)?> ShowGitHubSubmitAsync(this IDialogHost host, GitHubFile file, GitHubSubmitPlan plan) =>
        host.ShowAsync(GitHubSubmitDialog.Create(file, plan));
}
