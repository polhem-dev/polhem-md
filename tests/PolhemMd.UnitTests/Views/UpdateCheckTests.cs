using System.Net;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using PolhemMd.Credentials;
using PolhemMd.Settings;
using PolhemMd.Updates;
using PolhemMd.UnitTests.Updates;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

/// <summary>Finding out about a newer version: the daily check, the status bar, and Check for Updates.</summary>
public sealed class UpdateCheckTests : IDisposable
{
    private static readonly string s_latest = ReleaseFeed.Latest.ToString();

    private readonly TempDirectory _temp = new();
    private readonly ManualTimeProvider _clock = new();
    private readonly FakeHttpHandler _http = new();

    public void Dispose()
    {
        UpdateWindow.Open?.Close();
        _temp.Dispose();
    }

    [AvaloniaFact(DisplayName = "A newer version shows in every window's status bar, and opens with what changed in it")]
    public async Task OffersNewerVersion()
    {
        Publish("v0.4.0", "- Something new");
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();

        await workspace.CheckForUpdatesIfDueAsync();

        Assert.Equal("Version 0.4.0 available", window.UpdateText);
        Assert.Equal("Version 0.4.0 available", workspace.NewWindow().UpdateText);
        window.ShowUpdate();
        Assert.NotNull(UpdateWindow.Open);
        Assert.Equal(new Version(0, 4, 0), workspace.AvailableUpdate!.Version);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The version running, or an older one, is not offered")]
    public async Task SameVersionNotOffered()
    {
        Publish("v0.3.0", "");
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();

        await workspace.CheckForUpdatesIfDueAsync();

        Assert.Null(workspace.AvailableUpdate);
        Assert.Null(window.UpdateText);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "GitHub is asked once a day, and the answer is kept with the settings")]
    public async Task OnceADay()
    {
        Publish("v0.4.0", "");
        var workspace = NewWorkspace();

        await workspace.CheckForUpdatesIfDueAsync();
        _clock.Advance(TimeSpan.FromHours(23));
        await workspace.CheckForUpdatesIfDueAsync();
        Assert.Single(_http.Requests);

        var reopened = NewWorkspace();
        await reopened.CheckForUpdatesIfDueAsync();
        Assert.Single(_http.Requests);

        _clock.Advance(TimeSpan.FromHours(1));
        await reopened.CheckForUpdatesIfDueAsync();
        Assert.Equal(2, _http.Requests.Count);
    }

    [AvaloniaFact(DisplayName = "With the setting off, GitHub is never asked")]
    public async Task SettingOff()
    {
        Publish("v0.4.0", "");
        var workspace = NewWorkspace();
        workspace.Settings.CheckForUpdates = false;

        await workspace.CheckForUpdatesIfDueAsync();

        Assert.Empty(_http.Requests);
        Assert.Null(workspace.AvailableUpdate);
    }

    [AvaloniaFact(DisplayName = "A check that fails says nothing and is tried again at the next look")]
    public async Task FailureIsQuiet()
    {
        _http.Answer(s_latest, () => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        var workspace = NewWorkspace();

        await workspace.CheckForUpdatesIfDueAsync();

        Assert.Null(workspace.AvailableUpdate);
        Assert.Null(workspace.Settings.LastUpdateCheck);
        Assert.Null(UpdateWindow.Open);
        Publish("v0.4.0", "");
        await workspace.CheckForUpdatesIfDueAsync();
        Assert.NotNull(workspace.AvailableUpdate);
    }

    [AvaloniaFact(DisplayName = "A skipped version leaves the status bar and is not offered again, but a later one is")]
    public async Task SkipVersion()
    {
        Publish("v0.4.0", "");
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();
        await workspace.CheckForUpdatesIfDueAsync();

        workspace.SkipUpdate(workspace.AvailableUpdate!);

        Assert.Null(window.UpdateText);
        Assert.Equal("0.4.0", workspace.Settings.SkippedVersion);
        _clock.Advance(TimeSpan.FromDays(1));
        await workspace.CheckForUpdatesIfDueAsync();
        Assert.Null(workspace.AvailableUpdate);

        Publish("v0.5.0", "");
        _clock.Advance(TimeSpan.FromDays(1));
        await workspace.CheckForUpdatesIfDueAsync();
        Assert.Equal("Version 0.5.0 available", window.UpdateText);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Check for Updates shows a newer version even when it was skipped or the setting is off")]
    public async Task CheckNowShowsSkipped()
    {
        Publish("v0.4.0", "- Something new");
        var workspace = NewWorkspace();
        workspace.Settings.CheckForUpdates = false;
        workspace.Settings.SkippedVersion = "0.4.0";
        workspace.Settings.LastUpdateCheck = _clock.GetUtcNow();

        await workspace.CheckForUpdatesNowAsync(null);

        Assert.Single(_http.Requests);
        Assert.Equal(new Version(0, 4, 0), workspace.AvailableUpdate!.Version);
        Assert.Contains("Polhem MD 0.4.0 is available", Texts(UpdateWindow.Open!));
    }

    [AvaloniaFact(DisplayName = "Check for Updates says when the app is up to date, and why a check failed")]
    public async Task CheckNowSaysResult()
    {
        Publish("v0.3.0", "");
        var workspace = NewWorkspace();

        await workspace.CheckForUpdatesNowAsync(null);
        Assert.Contains("Polhem MD is up to date", Texts(UpdateWindow.Open!));

        _http.Answer(s_latest, () => new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("""{"message":"API rate limit exceeded"}""") });
        await workspace.CheckForUpdatesNowAsync(null);
        var texts = Texts(UpdateWindow.Open!);
        Assert.Contains("Could not check for updates", texts);
        Assert.Contains("API rate limit exceeded", texts);
    }

    [AvaloniaFact(DisplayName = "Turning the setting off in Settings takes a version found away from the status bar")]
    public async Task TurningOffDismisses()
    {
        Publish("v0.4.0", "");
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();
        await workspace.CheckForUpdatesIfDueAsync();
        var settings = new SettingsWindow(workspace);

        settings.CheckForUpdates.IsChecked = false;

        Assert.False(workspace.Settings.CheckForUpdates);
        Assert.Null(window.UpdateText);
        settings.Close();
        window.Close();
    }

    private void Publish(string tag, string notes) =>
        _http.Text(s_latest, ReleaseFeedTests.Release(tag, $"https://github.com/polhem-dev/polhem-md/releases/tag/{tag}", notes), "application/json");

    private Workspace NewWorkspace() => new(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()))
    {
        Http = _http.Client(),
        Clock = _clock,
        RunningVersion = new Version(0, 3, 0),
    };

    private static List<string?> Texts(Window window) =>
        [.. Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window).OfType<TextBlock>().Select(t => t.Text)];
}
