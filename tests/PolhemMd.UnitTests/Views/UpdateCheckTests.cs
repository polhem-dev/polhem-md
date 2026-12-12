using System.Globalization;
using System.Net;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using PolhemMd.Credentials;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Updates;
using PolhemMd.UnitTests.Updates;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

/// <summary>Finding out about a newer version: the daily check, the status bar, and Check for Updates.</summary>
[Collection(nameof(PolhemMd.UnitTests.Localization.InterfaceLanguageTests))]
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
        var appSession = NewAppSession();
        var window = appSession.NewWindow();

        await appSession.CheckForUpdatesIfDueAsync();

        Assert.Equal("Version 0.4.0 available", window.UpdateText);
        Assert.Equal("Version 0.4.0 available", appSession.NewWindow().UpdateText);
        window.ShowUpdate();
        Assert.NotNull(UpdateWindow.Open);
        Assert.Equal(new Version(0, 4, 0), appSession.AvailableUpdate!.Version);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "What changed shows in the interface language when the release has it, and in English otherwise")]
    public async Task NotesInInterfaceLanguage()
    {
        Publish("v0.4.0", "- Something new\n\n## 繁體中文\n\n- 新功能\n");
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await appSession.CheckForUpdatesIfDueAsync();
        try
        {
            Loc.SetCulture(CultureInfo.GetCultureInfo("zh-TW"));
            window.ShowUpdate();
            Assert.Equal("- 新功能", Notes(UpdateWindow.Open!));
            UpdateWindow.Open!.Close();
            Loc.SetCulture(CultureInfo.GetCultureInfo("ja-JP"));
            window.ShowUpdate();
            Assert.Equal("- Something new", Notes(UpdateWindow.Open!));
        }
        finally
        {
            Loc.SetCulture(CultureInfo.GetCultureInfo("en-US"));
        }
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The version running, or an older one, is not offered")]
    public async Task SameVersionNotOffered()
    {
        Publish("v0.3.0", "");
        var appSession = NewAppSession();
        var window = appSession.NewWindow();

        await appSession.CheckForUpdatesIfDueAsync();

        Assert.Null(appSession.AvailableUpdate);
        Assert.Null(window.UpdateText);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "GitHub is asked once a day, and the answer is kept with the settings")]
    public async Task OnceADay()
    {
        Publish("v0.4.0", "");
        var appSession = NewAppSession();

        await appSession.CheckForUpdatesIfDueAsync();
        _clock.Advance(TimeSpan.FromHours(23));
        await appSession.CheckForUpdatesIfDueAsync();
        Assert.Single(_http.Requests);

        var reopened = NewAppSession();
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
        var appSession = NewAppSession();
        appSession.Settings.CheckForUpdates = false;

        await appSession.CheckForUpdatesIfDueAsync();

        Assert.Empty(_http.Requests);
        Assert.Null(appSession.AvailableUpdate);
    }

    [AvaloniaFact(DisplayName = "A check that fails says nothing and is tried again at the next look")]
    public async Task FailureIsQuiet()
    {
        _http.Answer(s_latest, () => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        var appSession = NewAppSession();

        await appSession.CheckForUpdatesIfDueAsync();

        Assert.Null(appSession.AvailableUpdate);
        Assert.Null(appSession.Settings.LastUpdateCheck);
        Assert.Null(UpdateWindow.Open);
        Publish("v0.4.0", "");
        await appSession.CheckForUpdatesIfDueAsync();
        Assert.NotNull(appSession.AvailableUpdate);
    }

    [AvaloniaFact(DisplayName = "A skipped version leaves the status bar and is not offered again, but a later one is")]
    public async Task SkipVersion()
    {
        Publish("v0.4.0", "");
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await appSession.CheckForUpdatesIfDueAsync();

        appSession.SkipUpdate(appSession.AvailableUpdate!);

        Assert.Null(window.UpdateText);
        Assert.Equal("0.4.0", appSession.Settings.SkippedVersion);
        _clock.Advance(TimeSpan.FromDays(1));
        await appSession.CheckForUpdatesIfDueAsync();
        Assert.Null(appSession.AvailableUpdate);

        Publish("v0.5.0", "");
        _clock.Advance(TimeSpan.FromDays(1));
        await appSession.CheckForUpdatesIfDueAsync();
        Assert.Equal("Version 0.5.0 available", window.UpdateText);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A build the store updates never asks GitHub, and has no Check for Updates item or setting")]
    public async Task StoreBuildLeavesUpdatesToTheStore()
    {
        Publish("v0.4.0", "");
        var appSession = NewAppSession();
        appSession.OffersUpdates = false;

        appSession.StartUpdateChecks();
        await appSession.CheckForUpdatesIfDueAsync();
        var applicationMenu = AppMenu.CreateApplicationMenu(appSession);
        var settings = new SettingsWindow(appSession);
        settings.Show();

        Assert.Empty(_http.Requests);
        Assert.Null(appSession.AvailableUpdate);
        Assert.DoesNotContain(applicationMenu.Items.OfType<NativeMenuItem>(), i => i.Header == Loc.T(nameof(Strings.MenuItem_CheckForUpdates)));
        Assert.Null(TopLevel.GetTopLevel(settings.Sheet.CheckForUpdates));
        settings.Close();
    }

    [AvaloniaFact(DisplayName = "The app's own build offers Check for Updates in the menu and the setting")]
    public void DownloadBuildOffersUpdates()
    {
        var appSession = NewAppSession();

        var applicationMenu = AppMenu.CreateApplicationMenu(appSession);
        var settings = new SettingsWindow(appSession);
        settings.Show();

        Assert.True(appSession.OffersUpdates);
        Assert.Contains(applicationMenu.Items.OfType<NativeMenuItem>(), i => i.Header == Loc.T(nameof(Strings.MenuItem_CheckForUpdates)));
        Assert.NotNull(TopLevel.GetTopLevel(settings.Sheet.CheckForUpdates));
        settings.Close();
    }

    [AvaloniaFact(DisplayName = "Check for Updates shows a newer version even when it was skipped or the setting is off")]
    public async Task CheckNowShowsSkipped()
    {
        Publish("v0.4.0", "- Something new");
        var appSession = NewAppSession();
        appSession.Settings.CheckForUpdates = false;
        appSession.Settings.SkippedVersion = "0.4.0";
        appSession.Settings.LastUpdateCheck = _clock.GetUtcNow();

        await appSession.CheckForUpdatesNowAsync(null);

        Assert.Single(_http.Requests);
        Assert.Equal(new Version(0, 4, 0), appSession.AvailableUpdate!.Version);
        Assert.Contains("Polhem MD 0.4.0 is available", Texts(UpdateWindow.Open!));
    }

    [AvaloniaFact(DisplayName = "Check for Updates says when the app is up to date, and why a check failed")]
    public async Task CheckNowSaysResult()
    {
        Publish("v0.3.0", "");
        var appSession = NewAppSession();

        await appSession.CheckForUpdatesNowAsync(null);
        Assert.Contains("Polhem MD is up to date", Texts(UpdateWindow.Open!));

        _http.Answer(s_latest, () => new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("""{"message":"API rate limit exceeded"}""") });
        await appSession.CheckForUpdatesNowAsync(null);
        var texts = Texts(UpdateWindow.Open!);
        Assert.Contains("Could not check for updates", texts);
        Assert.Contains("API rate limit exceeded", texts);
    }

    [AvaloniaFact(DisplayName = "Turning the setting off in Settings takes a version found away from the status bar")]
    public async Task TurningOffDismisses()
    {
        Publish("v0.4.0", "");
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await appSession.CheckForUpdatesIfDueAsync();
        var settings = new SettingsWindow(appSession);

        settings.Sheet.CheckForUpdates.IsChecked = false;

        Assert.False(appSession.Settings.CheckForUpdates);
        Assert.Null(window.UpdateText);
        settings.Close();
        window.Close();
    }

    private void Publish(string tag, string notes) =>
        _http.Text(s_latest, ReleaseFeedTests.Release(tag, $"https://github.com/polhem-dev/polhem-md/releases/tag/{tag}", notes), "application/json");

    private AppSession NewAppSession() => new(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()))
    {
        Http = _http.Client(),
        Clock = _clock,
        RunningVersion = new Version(0, 3, 0),
    };

    private static string? Notes(Window window) =>
        Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window).OfType<Polhem.Markdown.Avalonia.MarkdownViewer>().Single().Markdown;

    private static List<string?> Texts(Window window) =>
        [.. Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window).OfType<TextBlock>().Select(t => t.Text)];
}
