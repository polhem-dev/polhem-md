using PolhemMd.GitHub;

namespace PolhemMd.Views;

/// <summary>The questions the documents in the window ask, as dialogs over it.</summary>
internal sealed partial class DocumentWindow
{
    /// <inheritdoc/>
    public Task<int> ShowMessageAsync(string title, string message, params string[] buttons) =>
        MessageDialog.ShowAsync(this, title, message, buttons);

    /// <inheritdoc/>
    public Task<(string Message, string Branch)?> ShowGitHubSubmitAsync(GitHubFile file, GitHubSubmitPlan plan) =>
        GitHubSubmitDialog.ShowAsync(this, file, plan);
}
