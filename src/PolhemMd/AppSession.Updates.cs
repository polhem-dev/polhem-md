using Avalonia.Controls;
using Avalonia.Threading;
using PolhemMd.GitHub;
using PolhemMd.Updates;
using PolhemMd.Views;

namespace PolhemMd;

/// <summary>Finding out whether a newer version of the app is published, once a day and when the user asks.</summary>
internal sealed partial class AppSession
{
    /// <summary>How long after learning the latest version the app asks again.</summary>
    internal static readonly TimeSpan UpdateCheckInterval = TimeSpan.FromDays(1);

    /// <summary>
    /// How often a running app looks whether the daily check is due, so an app left open for days still hears of a new
    /// version, and a check that failed is tried again.
    /// </summary>
    private static readonly TimeSpan s_updateTimerPeriod = TimeSpan.FromHours(1);

    private ITimer? _updateTimer;
    private Task<AppRelease?>? _readingRelease;

    /// <summary>The clock the daily check goes by; tests put a manual one here.</summary>
    internal TimeProvider Clock { get; set; } = TimeProvider.System;

    /// <summary>
    /// Whether the app looks for its own updates: not in the Mac App Store build, which the store updates (see
    /// <see cref="AppDistribution"/>). Without it there is no daily check, no menu item and no setting. Tests set it.
    /// </summary>
    internal bool OffersUpdates { get; set; } = !AppDistribution.IsMacAppStore;

    /// <summary>The version of the app running, which a release must be newer than; tests set another.</summary>
    internal Version RunningVersion { get; set; } = AppVersion.Current;

    /// <summary>The newer version the status bar offers, or <see langword="null"/> while there is none to offer.</summary>
    public AppRelease? AvailableUpdate { get; private set; }

    /// <summary>Raised when <see cref="AvailableUpdate"/> changes; the windows' status bars follow it.</summary>
    public event EventHandler? AvailableUpdateChanged;

    /// <summary>Checks now if the daily check is due, and then looks again every hour while the app runs.</summary>
    public void StartUpdateChecks()
    {
        if (!OffersUpdates)
        {
            return;
        }
        _ = CheckForUpdatesIfDueAsync();
        _updateTimer ??= Clock.CreateTimer(
            _ => Dispatcher.UIThread.Post(() => _ = CheckForUpdatesIfDueAsync()),
            null,
            s_updateTimerPeriod,
            s_updateTimerPeriod);
    }

    /// <summary>
    /// Asks GitHub for the latest version when the setting allows it and a day has passed since the last answer, and
    /// offers it in the status bar when it is newer and not the version the user skipped.
    /// </summary>
    internal async Task CheckForUpdatesIfDueAsync()
    {
        if (!OffersUpdates || !Settings.CheckForUpdates || (Settings.LastUpdateCheck is { } last && Clock.GetUtcNow() - last < UpdateCheckInterval))
        {
            return;
        }
        AppRelease? release;
        try
        {
            release = await ReadLatestReleaseAsync();
        }
        catch (GitHubException)
        {
            // NOTE: a check the user did not ask for says nothing when it fails, as when the computer is offline. The
            // last check is not moved, so the hourly look tries again.
            return;
        }
        var offered = release is not null && release.Version > RunningVersion && !IsSkipped(release) ? release : null;
        SetAvailableUpdate(offered);
    }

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

    /// <summary>Stops offering the version: the daily check leaves it out from now on, and offers only a later one.</summary>
    public void SkipUpdate(AppRelease release)
    {
        Settings.SkippedVersion = release.Version.ToString();
        SaveSettings();
        if (AvailableUpdate == release)
        {
            SetAvailableUpdate(null);
        }
    }

    /// <summary>Stops offering a version found earlier, as when the user turns the daily check off.</summary>
    public void DismissUpdate() => SetAvailableUpdate(null);

    private bool IsSkipped(AppRelease release) => AppVersion.Parse(Settings.SkippedVersion) == release.Version;

    private void SetAvailableUpdate(AppRelease? release)
    {
        if (AvailableUpdate == release)
        {
            return;
        }
        AvailableUpdate = release;
        AvailableUpdateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// The latest release, read once for checks that overlap, such as the hourly look and Check for Updates. An answer
    /// moves the last check, so the daily check waits a day after it.
    /// </summary>
    private async Task<AppRelease?> ReadLatestReleaseAsync()
    {
        _readingRelease ??= ReadAsync();
        try
        {
            return await _readingRelease;
        }
        finally
        {
            _readingRelease = null;
        }

        async Task<AppRelease?> ReadAsync()
        {
            var release = await ReleaseFeed.ReadLatestAsync(Http, CancellationToken.None);
            Settings.LastUpdateCheck = Clock.GetUtcNow();
            SaveSettings();
            return release;
        }
    }
}
