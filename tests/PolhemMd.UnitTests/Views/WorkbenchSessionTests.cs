using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PolhemMd.Credentials;
using PolhemMd.Folders;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.UnitTests.Documents;
using PolhemMd.UnitTests.GitHub;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

/// <summary>
/// The session of the desktop layout over a whole page, as in a wide browser window, which shows one
/// <see cref="WorkbenchView"/> with its dialogs as cards over it.
/// </summary>
public sealed class WorkbenchSessionTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "A file opens in a tab of the workbench, is found again by its path, and names the page's title")]
    public async Task OpensFileInTab()
    {
        var file = _temp.File("notes.md", "# Notes\n");
        var titles = new List<string>();
        using var session = NewSession(titles.Add);
        Assert.Throws<InvalidOperationException>(() => session.View);

        var window = Host(session);
        await session.OpenFileAsync(file, null);

        var tab = Assert.Single(session.View.Workbench.Tabs);
        Assert.Same(tab, session.FindDocument(file));
        Assert.Equal("notes.md", titles[^1]);

        // Opened again, the file shows in the tab it has.
        await session.OpenFileAsync(file, session.View.Workbench);
        Assert.Single(session.View.Workbench.Tabs);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The settings show as a card over the workbench, once, and close with Cancel")]
    public void SettingsAsCard()
    {
        using var session = NewSession();
        var window = Host(session);

        session.ShowSettings(null, SettingsPage.Models);
        Dispatcher.UIThread.RunJobs();
        var sheet = Assert.IsType<SettingsSheet>(session.View.Settings);
        Assert.True(session.View.Overlay.IsShowing);
        Assert.Equal(SettingsPage.Models, sheet.SelectedPage);

        // Asked for again, the settings shown go to the page asked for.
        session.ShowConnection(null, ConnectionService.GitHub);
        Assert.Same(sheet, session.View.Settings);
        Assert.Equal(SettingsPage.Connections, sheet.SelectedPage);

        sheet.SelectPage(SettingsPage.Models);
        Dispatcher.UIThread.RunJobs();
        Click(sheet, Loc.T(nameof(Strings.Action_Cancel)));
        Dispatcher.UIThread.RunJobs();
        Assert.Null(session.View.Settings);
        Assert.False(session.View.Overlay.IsShowing);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The settings card has a close button, which closes it on any page")]
    public void SettingsCardCloseButton()
    {
        using var session = NewSession();
        var window = Host(session);

        session.ShowSettings(null, SettingsPage.General);
        Dispatcher.UIThread.RunJobs();
        var sheet = Assert.IsType<SettingsSheet>(session.View.Settings);
        var close = Assert.IsType<PolhemMd.Theme.IconButton>(sheet.CloseButton);
        Assert.True(close.IsEffectivelyVisible);

        close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.Null(session.View.Settings);
        Assert.False(session.View.Overlay.IsShowing);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The repository picker shows as a card, which Cancel closes without a repository")]
    public async Task RepositoryPickerAsCard()
    {
        using var session = NewSession();
        var window = Host(session);

        var cancelled = session.View.PickRepositoryAsync();
        Dispatcher.UIThread.RunJobs();
        var picker = session.View.Overlay.GetVisualDescendants().OfType<RepositoryPicker>().Single();
        await UntilAsync(() => picker.ShowsNotConnected);
        Click(picker, Loc.T(nameof(Strings.Action_Cancel)));
        Assert.Null(await cancelled);
        Assert.False(session.View.Overlay.IsShowing);
        Assert.Null(session.View.Settings);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Where GitHub connects with a token, the repository picker takes one in place and then lists the repositories it reaches")]
    public async Task RepositoryPickerWithToken()
    {
        using var github = new FakeGitHub();
        github.On("GET user", """{"login":"octo"}""")
            .On("GET user/repos?per_page=100&page=1", """[{"name":"site","owner":{"login":"acme"}},{"name":"notes","owner":{"login":"octo"}}]""");
        using var session = new WorkbenchSession(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()), NoFolderBookmarks.Instance)
        {
            GitHubByToken = true,
            Http = new HttpClient(github, disposeHandler: false),
        };
        var window = Host(session);

        _ = session.View.PickRepositoryAsync();
        Dispatcher.UIThread.RunJobs();
        var picker = session.View.Overlay.GetVisualDescendants().OfType<RepositoryPicker>().Single();
        await UntilAsync(() => picker.ShowsNotConnected);
        var form = Assert.IsType<GitHubTokenForm>(picker.TokenForm);
        form.Token.Text = "github_pat_x";
        await form.ConnectAsync();

        await UntilAsync(() => picker.Repositories.Any());
        Assert.Equal(["acme/site", "octo/notes"], picker.Repositories.Select(r => r.FullName));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A recent folder that is gone is said so and taken off the list")]
    public async Task RecentFolderGone()
    {
        using var session = NewSession();
        var window = Host(session);
        var gone = new SavedWorkspace { Folder = Path.Combine(_temp.Path, "gone") };
        session.Settings.RecentWorkspaces.Add(gone);

        var opening = session.OpenRecentWorkspaceAsync(gone, session.View.Workbench);
        Dispatcher.UIThread.RunJobs();
        Assert.True(session.View.Overlay.IsShowing);
        Click(session.View.Overlay, Loc.T(nameof(Strings.Action_OK)));
        await opening;

        Assert.DoesNotContain(gone, session.Settings.RecentWorkspaces);
        Assert.Null(session.View.Workbench.Workspace);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The status bar says when saving the document shown downloads a new file, and only then")]
    public async Task DownloadNote()
    {
        using var session = NewSession();
        var window = Host(session);
        var workbench = session.View.Workbench;

        await workbench.OpenStoredFileAsync(new MemoryStoredFile("down.md", "# Down"u8.ToArray(), null) { CanWrite = false });
        Assert.True(workbench.ActiveDocument.SavesByDownload);
        Assert.True(workbench.ShowsDownloadNote);

        await workbench.OpenStoredFileAsync(new MemoryStoredFile("place.md", "# Place"u8.ToArray()));
        Assert.False(workbench.ActiveDocument.SavesByDownload);
        Assert.False(workbench.ShowsDownloadNote);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Where the session keeps unsaved texts, a new document and a picked file come back in the next run with a bar")]
    public async Task RestoresUnsavedTexts()
    {
        using (var first = NewSession(keepsUnsavedTexts: true))
        {
            var window = Host(first);
            var workbench = first.View.Workbench;
            workbench.ActiveDocument.Editor.Markdown = "draft";
            Dispatcher.UIThread.RunJobs();
            workbench.ActiveDocument.FlushAutoSave();
            await workbench.OpenStoredFileAsync(new MemoryStoredFile("down.md", "# Down"u8.ToArray(), null) { CanWrite = false });
            workbench.ActiveDocument.Editor.Replace(6, 0, "!");
            Dispatcher.UIThread.RunJobs();
            workbench.ActiveDocument.FlushAutoSave();

            // Kept, the changes are not lost when the page goes.
            Assert.False(first.HasChangesToLose());
            Assert.False(workbench.ActiveDocument.ShowsRestoredBar);
            window.Close();
        }

        using var second = NewSession(keepsUnsavedTexts: true);
        var again = Host(second);
        Dispatcher.UIThread.RunJobs();
        var tabs = second.View.Workbench.Tabs;
        Assert.Equal(2, tabs.Count);
        Assert.Equal(("draft", "# Down!"), (tabs[0].Document.Text, tabs[1].Document.Text));
        Assert.Equal("down.md", tabs[1].Document.DisplayName);
        Assert.True(tabs[1].SavesByDownload);
        Assert.All(tabs, t => Assert.True(t.ShowsRestoredBar));

        // Discard takes a file back to its text, and closes a new document's tab.
        var file = tabs[1];
        await file.DiscardRestoredAsync();
        Assert.Equal("# Down", file.Document.Text);
        Assert.False(file.ShowsRestoredBar);
        await tabs[0].DiscardRestoredAsync();
        Assert.Same(file, Assert.Single(second.View.Workbench.Tabs));
        Assert.Empty(second.UnsavedDocuments.LoadAll());
        again.Close();
    }

    [AvaloniaFact(DisplayName = "Without a session that keeps unsaved texts, a new document's text is not kept")]
    public void KeepsNothingByDefault()
    {
        using var session = NewSession();
        var window = Host(session);
        session.View.Workbench.ActiveDocument.Editor.Markdown = "draft";
        Dispatcher.UIThread.RunJobs();
        session.View.Workbench.ActiveDocument.FlushAutoSave();

        Assert.Empty(session.UnsavedDocuments.LoadAll());
        Assert.True(session.HasChangesToLose());
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A picked file that has a path opens as a file of this computer, in a tab of the workbench")]
    public async Task OpensPickedFile()
    {
        var path = _temp.File("local.md", "# Local\n");
        using var session = NewSession();
        var window = Host(session);
        var workbench = session.View.Workbench;
        var local = await window.StorageProvider.TryGetFileFromPathAsync(new Uri(path));

        await workbench.OpenPickedAsync([local!]);

        Assert.Same(workbench.ActiveDocument, session.FindDocument(path));
        Assert.Null(workbench.ActiveDocument.Document.Stored);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The session takes whether picked files are written in place from the app")]
    public void PickedFilesWritableFromApp()
    {
        var app = new TestApp(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), writable: false) { WideLayout = true };
        app.Start();
        Assert.False(app.WorkbenchSession!.PickedFilesWritable);
        app.WorkbenchSession.Dispose();

        Assert.True(NewSession().PickedFilesWritable);
    }

    [AvaloniaFact(DisplayName = "The sessions the app starts offer no update checks, and read web pages and images as the app says")]
    public void SessionChoicesFromApp()
    {
        var app = new TestApp(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), readsWebPages: false) { WideLayout = true };
        app.Start();
        Assert.False(app.WorkbenchSession!.ReadsWebPages);
        Assert.True(app.WorkbenchSession.ReadsImagesAsWebPage);
        Assert.False(app.WorkbenchSession.OffersUpdates);
        app.WorkbenchSession.Dispose();

        var narrow = new TestApp(new SettingsStore(Path.Combine(_temp.Path, "settings.json")));
        narrow.Start();
        Assert.True(narrow.Session!.ReadsWebPages);
        Assert.False(narrow.Session.ReadsImagesAsWebPage);
        Assert.False(narrow.Session.OffersUpdates);
    }

    [AvaloniaFact(DisplayName = "Without a menu bar the workbench's toolbar exports the document, as an HTML page or a PDF")]
    public void ExportButton()
    {
        using var session = NewSession();
        var window = Host(session);
        var workbench = window.GetVisualDescendants().OfType<DocumentWorkbench>().Single();

        var flyout = Assert.IsType<MenuFlyout>(workbench.ExportButton?.Flyout);
        Assert.Equal(["HTML…", "PDF…"], flyout.Items.Cast<MenuItem>().Select(i => i.Header as string));
        Assert.Equal("Export", ToolTip.GetTip(workbench.ExportButton!) as string);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A change of settings is saved, gives the app its theme, and reaches the workbench")]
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
            Assert.True(File.Exists(Path.Combine(_temp.Path, "settings.json")));
            window.Close();
        }
        finally
        {
            app.RequestedThemeVariant = ThemeVariant.Default;
        }
    }

    [AvaloniaFact(DisplayName = "A blank tab starts on the welcome alone, without the document's tools, until New Document or a file")]
    public async Task StartPage()
    {
        using var session = NewSession();
        var window = Host(session);
        var workbench = session.View.Workbench;
        var view = workbench.ActiveDocument;

        Assert.True(view.ShowsStartPage);
        Assert.True(view.ShowsWelcome);
        Assert.False(view.Editor.IsEffectivelyVisible);
        Assert.False(workbench.ShowsDocumentTools);
        // The sidebar shows, so the welcome leaves the workspaces to it; hidden, the welcome offers them.
        Assert.False(view.WelcomeOffersWorkspaces);
        workbench.ToggleSidebar();
        Assert.True(view.WelcomeOffersWorkspaces);
        workbench.ToggleSidebar();

        view.StartDocument();
        Dispatcher.UIThread.RunJobs();
        Assert.False(view.ShowsStartPage);
        Assert.Equal(DocumentMode.Edit, workbench.Mode);
        Assert.True(view.Editor.IsEffectivelyVisible);
        Assert.True(workbench.ShowsDocumentTools);

        await session.OpenFileAsync(_temp.File("notes.md", "# Notes"), workbench);
        Assert.False(workbench.ActiveDocument.ShowsStartPage);
        Assert.True(workbench.ShowsDocumentTools);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Where saving downloads a copy, the first save says so and can be cancelled, and later saves do not ask")]
    public async Task ExplainsDownloadSaveOnce()
    {
        using var session = new WorkbenchSession(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()), NoFolderBookmarks.Instance) { PickedFilesWritable = false };
        var window = Host(session);
        var view = session.View.Workbench.ActiveDocument;
        view.Editor.Markdown = "draft";
        Dispatcher.UIThread.RunJobs();

        var cancelled = view.SaveAsync();
        Dispatcher.UIThread.RunJobs();
        Assert.True(session.View.Overlay.IsShowing);
        Click(session.View, "Cancel");
        Assert.False(await cancelled);
        Assert.False(session.Settings.ExplainedDownloadSave);

        var saving = view.SaveAsync();
        Dispatcher.UIThread.RunJobs();
        Click(session.View, "Download");
        await saving;
        Assert.True(session.Settings.ExplainedDownloadSave);

        // Asked once, the next save goes straight to the download.
        var again = view.SaveAsync();
        Dispatcher.UIThread.RunJobs();
        Assert.False(session.View.Overlay.IsShowing);
        await again;
        window.Close();
    }

    [AvaloniaFact(DisplayName = "With the wide layout the app starts the workbench's session, which names the page through the app")]
    public async Task AppStartsWideLayout()
    {
        var app = new TestApp(new SettingsStore(Path.Combine(_temp.Path, "settings.json"))) { WideLayout = true };

        var view = Assert.IsType<WorkbenchView>(app.Start());

        Assert.Null(app.Session);
        Assert.NotNull(app.WorkbenchSession);
        Assert.Same(app.WorkbenchSession.View, view);
        var window = new Window { Width = 1200, Height = 800, Content = view };
        window.Show();
        await app.WorkbenchSession.OpenFileAsync(_temp.File("a.md", "a"), null);
        Assert.Equal("a.md", app.Titles[^1]);
        window.Close();
        app.WorkbenchSession.Dispose();
    }

    /// <summary>Clicks the button inside <paramref name="root"/> that says <paramref name="text"/>.</summary>
    private static void Click(Visual root, string text)
    {
        var button = root.GetVisualDescendants().OfType<Button>().First(b => b.IsEffectivelyVisible && b.Content as string == text);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    private static async Task UntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(5);
        }
        Assert.True(condition());
    }

    private WorkbenchSession NewSession(Action<string>? showTitle = null, bool keepsUnsavedTexts = false) =>
        new(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()), NoFolderBookmarks.Instance, showTitle: showTitle) { KeepsUnsavedTexts = keepsUnsavedTexts };

    private static Window Host(WorkbenchSession session)
    {
        var window = new Window { Width = 1200, Height = 800, Content = session.Show() };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    // The settings file names the language, so starting the app leaves the tests in English.
    private sealed class TestApp(SettingsStore store, bool writable = true, bool readsWebPages = true) : SingleViewApp
    {
        protected override bool PickedFilesWritable => writable;

        protected override bool ReadsWebPages => readsWebPages;

        // The web app is the one that sets both.
        protected override bool ReadsImagesAsWebPage => !readsWebPages;

        public List<string> Titles { get; } = [];

        protected override SettingsStore CreateSettingsStore()
        {
            store.Save(new AppSettings { Language = "en-US" });
            return store;
        }

        protected override void ShowTitle(string title) => Titles.Add(title);
    }
}
