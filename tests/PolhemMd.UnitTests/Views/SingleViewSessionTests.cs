using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using PolhemMd.Credentials;
using PolhemMd.Folders;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

/// <summary>The session of the phone, tablet and browser front ends, which shows one <see cref="MainView"/>.</summary>
public sealed class SingleViewSessionTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "The session has no view until it shows one, and a file it opens is found again by its path")]
    public async Task OpensAndFindsFile()
    {
        var file = Path.Combine(_temp.Path, "notes.md");
        File.WriteAllText(file, "# Notes\n");
        using var session = NewSession();
        Assert.Throws<InvalidOperationException>(() => session.Main);

        var window = Host(session);
        await session.OpenFileAsync(file, null);
        await MainViewTests.SettledAsync(session.Main);

        var page = Assert.IsType<DocumentPage>(session.Main.Pages.CurrentPage);
        Assert.Same(page.View, session.FindDocument(file));
        Assert.Null(session.FindDocument(Path.Combine(_temp.Path, "other.md")));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Settings and connections open as pages of the view")]
    public async Task SettingsArePages()
    {
        using var session = NewSession();
        var window = Host(session);

        session.ShowConnection(null, ConnectionService.GitHub);
        await MainViewTests.SettledAsync(session.Main);

        var page = Assert.IsType<SettingsKindPage>(session.Main.Pages.CurrentPage);
        Assert.Equal(SettingsPage.Connections, page.Kind);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A change of settings is saved and gives the app the theme it asks for")]
    public void SettingsChangeAppliesTheme()
    {
        var app = Application.Current!;
        try
        {
            using var session = NewSession();
            var window = Host(session);

            session.Settings.Theme = ThemePreference.Dark;
            session.OnSettingsChanged();
            Assert.Equal(ThemeVariant.Dark, app.RequestedThemeVariant);
            session.Settings.Theme = ThemePreference.Light;
            session.OnSettingsChanged();
            Assert.Equal(ThemeVariant.Light, app.RequestedThemeVariant);

            Assert.True(File.Exists(Path.Combine(_temp.Path, "settings.json")));
            window.Close();
        }
        finally
        {
            app.RequestedThemeVariant = ThemeVariant.Default;
        }
    }

    [AvaloniaFact(DisplayName = "The single-view app starts a session over the settings it is given and shows its view")]
    public void AppStartsSession()
    {
        var app = new TestSingleViewApp(new SettingsStore(Path.Combine(_temp.Path, "settings.json")));

        var main = app.Start();

        Assert.NotNull(app.Session);
        Assert.Same(app.Session.Main, main);
        Assert.Equal("en-US", app.Session.Settings.Language);
        app.Session.Dispose();
    }

    [Fact(DisplayName = "Where the system keeps no bookmarks, none is made and none resolves")]
    public void NoBookmarks()
    {
        Assert.Null(NoFolderBookmarks.Instance.Create(_temp.Path));
        Assert.Null(NoFolderBookmarks.Instance.Resolve("bookmark", out var isStale));
        Assert.False(isStale);
    }

    private SingleViewSession NewSession() =>
        new(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()), NoFolderBookmarks.Instance);

    private static Window Host(SingleViewSession session)
    {
        var window = new Window { Width = 390, Height = 844, Content = session.Show() };
        window.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        return window;
    }

    // The settings file names the language, so starting the app leaves the tests in English.
    private sealed class TestSingleViewApp(SettingsStore store) : SingleViewApp
    {
        protected override SettingsStore CreateSettingsStore()
        {
            store.Save(new AppSettings { Language = "en-US" });
            return store;
        }
    }
}
