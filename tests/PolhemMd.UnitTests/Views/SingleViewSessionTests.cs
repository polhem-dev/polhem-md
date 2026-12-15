using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.Folders;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.UnitTests.Documents;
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

        var card = Assert.IsType<ConnectionCardPage>(session.Main.Pages.CurrentPage);
        Assert.IsType<GitHubConnectionCard>(card.Card);
        await session.Main.Pages.PopAsync();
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

    [AvaloniaFact(DisplayName = "A page whose file saves by download says so under its name and on its Save button")]
    public async Task PageSavesByDownload()
    {
        using var session = NewSession();
        var window = Host(session);

        await session.Main.OpenStoredFileAsync(new MemoryStoredFile("down.md", "# Down"u8.ToArray(), null) { CanWrite = false });
        await MainViewTests.SettledAsync(session.Main);
        var page = Assert.IsType<DocumentPage>(session.Main.Pages.CurrentPage);
        page.EditButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

        Assert.Equal("Saving downloads a new file", page.StatusText);
        Assert.True(page.SaveButton.IsVisible);
        Assert.StartsWith("Download", ToolTip.GetTip(page.SaveButton) as string);
        window.Close();
    }

    [Fact(DisplayName = "Where the system keeps no bookmarks, none is made and none resolves")]
    public void NoBookmarks()
    {
        Assert.Null(NoFolderBookmarks.Instance.Create(_temp.Path));
        Assert.Null(NoFolderBookmarks.Instance.Resolve("bookmark", out var isStale));
        Assert.False(isStale);
    }

    [Fact(DisplayName = "A picked item is read where its bookmark resolves, which starts the app's access to it")]
    public void PickedItemThroughBookmark()
    {
        var file = Path.Combine(_temp.Path, "notes.md");
        var resolved = Path.Combine(_temp.Path, "resolved.md");
        var bookmarks = new MapBookmarks { ["picked"] = resolved };
        using var session = NewSession(bookmarks);

        Assert.Equal(resolved, session.PathOfPicked("picked", file));
        // Where no bookmark is made, or none resolves, the item's own path is taken.
        Assert.Equal(file, session.PathOfPicked(null, file));
        Assert.Equal(file, session.PathOfPicked("unknown", file));
    }

    [AvaloniaFact(DisplayName = "A picked file is read at its own path where the bookmarks resolve none of its bookmark")]
    public async Task PickedFileByPath()
    {
        var file = _temp.File("notes.md", "# Notes\n");
        using var session = NewSession();
        var window = Host(session);
        var picked = await window.StorageProvider.TryGetFileFromPathAsync(new Uri(file));

        Assert.NotNull(picked);
        Assert.Equal(file, await session.PathOfPickedAsync(picked));
    }

    [AvaloniaFact(DisplayName = "Nothing picked to open leaves the view on the page it was")]
    public async Task NothingPicked()
    {
        using var session = NewSession();
        var window = Host(session);
        var home = session.Main.Pages.CurrentPage;

        await session.Main.OpenFileAsync();

        Assert.Same(home, session.Main.Pages.CurrentPage);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Where the system cannot pick a folder, opening one says so and leaves the view on the page it was")]
    public async Task CannotPickFolder()
    {
        using var session = NewSession();
        var window = Host(session);
        var home = session.Main.Pages.CurrentPage;
        Assert.False(window.StorageProvider.CanPickFolder);

        var opening = session.Main.OpenFolderAsync();
        Dispatcher.UIThread.RunJobs();
        var overlay = session.Main.Overlay;
        Assert.True(overlay.IsShowing);
        Assert.Contains(Dialogs.All<TextBlock>(overlay), t => t.Text == Loc.T(nameof(Strings.Dialog_CannotPickFolder)));
        Dialogs.Click(Dialogs.All<Button>(overlay).Single(b => b.IsDefault));
        await opening;

        Assert.Same(home, session.Main.Pages.CurrentPage);
        window.Close();
    }

    [Fact(DisplayName = "A recent file is opened at its path while it is there, and where its bookmark finds it once it moved")]
    public void FindsRecentFile()
    {
        var file = Path.Combine(_temp.Path, "notes.md");
        var moved = Path.Combine(_temp.Path, "moved.md");
        File.WriteAllText(file, "# Notes\n");
        var bookmarks = new MapBookmarks { ["notes"] = moved };
        using var session = NewSession(bookmarks);
        var recent = new RecentDocument { Path = file, Bookmark = "notes" };
        session.Settings.RecentDocuments.Add(recent);

        Assert.Equal(file, session.FindFile(recent));
        Assert.Contains(recent, session.Settings.RecentDocuments);

        File.Move(file, moved);
        Assert.Equal(moved, session.FindFile(recent));
        Assert.DoesNotContain(recent, session.Settings.RecentDocuments);
        Assert.Throws<ArgumentException>(() => session.FindFile(new RecentDocument { Address = new Uri("https://example.com/a.md") }));
    }

    private SingleViewSession NewSession(IFolderBookmarks? bookmarks = null) =>
        new(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()), bookmarks ?? NoFolderBookmarks.Instance);

    private sealed class MapBookmarks : Dictionary<string, string>, IFolderBookmarks
    {
        public string? Create(string folder) => null;

        public string? Resolve(string bookmark, out bool isStale)
        {
            isStale = false;
            return TryGetValue(bookmark, out var path) ? path : null;
        }
    }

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
