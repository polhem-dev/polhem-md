using Avalonia.Controls;
using PolhemMd.GitHub;
using PolhemMd.Localization;

namespace PolhemMd.Views;

/// <summary>Says what kept GitHub from doing what was asked, offering what the user can do about it.</summary>
internal static class GitHubFailureDialog
{
    /// <param name="owner">The window the message shows over.</param>
    /// <param name="appSession">The app session, whose settings open on the Connections page when GitHub wants a sign-in.</param>
    /// <param name="ex">What GitHub answered.</param>
    /// <param name="file">The file asked for, or a file of the repository asked for, which the message names.</param>
    /// <param name="titleKey">A key of <see cref="Strings"/> for the message's title.</param>
    public static async Task ShowAsync(Window owner, AppSession appSession, GitHubException ex, GitHubFile file, string titleKey)
    {
        var title = Loc.T(titleKey);
        switch (ex.Failure)
        {
            case GitHubFailure.SignInNeeded:
                if (await MessageDialog.ShowAsync(owner, title, Loc.T(nameof(Strings.GitHub_SignInAgain)), Loc.T(nameof(Strings.GitHub_Connect)), Loc.T(nameof(Strings.Action_Cancel))) == 0)
                {
                    appSession.ShowConnection(owner, ConnectionService.GitHub);
                }
                break;

            // GitHub answers a repository the app may not read as one that is not there, so both offer to install it.
            case GitHubFailure.NotFound:
            case GitHubFailure.NotInstalled:
                var key = ex.Failure == GitHubFailure.NotFound ? nameof(Strings.GitHub_NotFoundMessage) : nameof(Strings.GitHub_NotInstalledMessage);
                if (await MessageDialog.ShowAsync(owner, title, Loc.F(key, file.FullName, file.Path, file.Branch), Loc.T(nameof(Strings.GitHub_Install)), Loc.T(nameof(Strings.Action_Cancel))) == 0)
                {
                    await owner.Launcher.LaunchUriAsync(GitHubApp.InstallPage);
                }
                break;

            default:
                await MessageDialog.ShowAsync(owner, title, ex.Message, Loc.T(nameof(Strings.Action_OK)));
                break;
        }
    }
}
