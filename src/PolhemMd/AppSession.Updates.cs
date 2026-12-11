using Avalonia.Controls;
using Avalonia.Threading;
using PolhemMd.GitHub;
using PolhemMd.Updates;
using PolhemMd.Views;

namespace PolhemMd;

/// <summary>Finding out whether a newer version of the app is published, once a day and when the user asks.</summary>
internal sealed partial class AppSession
{
    /// <summary>
    /// Checks at once, whatever the setting and the last check, and says what it found: the newer version, even one the
    /// user skipped; that the app is up to date; or why the check failed.
    /// </summary>
    public async Task CheckForUpdatesNowAsync(Window? owner)
    {
        AppRelease? release;
        try
        {
            release = await ReadLatestReleaseAsync();
        }
        catch (GitHubException ex)
        {
            UpdateWindow.ShowFailed(owner, ex.Message);
            return;
        }
        if (release is not null && release.Version > RunningVersion)
        {
            SetAvailableUpdate(release);
            UpdateWindow.ShowRelease(owner, this, release);
        }
        else
        {
            SetAvailableUpdate(null);
            UpdateWindow.ShowUpToDate(owner, RunningVersion);
        }
    }

    /// <summary>Shows the version the status bar offers, with what changed in it.</summary>
    public void ShowAvailableUpdate(Window? owner)
    {
        if (AvailableUpdate is { } release)
        {
            UpdateWindow.ShowRelease(owner, this, release);
        }
    }

}
