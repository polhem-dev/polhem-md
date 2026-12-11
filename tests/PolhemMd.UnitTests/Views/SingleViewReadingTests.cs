using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Polhem.Markdown.Avalonia;
using PolhemMd.Credentials;
using PolhemMd.GitHub;
using PolhemMd.Settings;
using PolhemMd.UnitTests.GitHub;
using PolhemMd.UnitTests.GoogleDrive;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

/// <summary>The single-view UI's reading page: a document on a page of its own, in the reader with its table of contents.</summary>
public sealed class SingleViewReadingTests : IDisposable
{
    private const string Text = "# Notes\n\n## First\n\nOne.\n\n## Second\n\nTwo.\n";

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "A file of a workspace opens in the reader on a page of its own, and goes on the recent list")]
    public async Task FileFromWorkspace()
    {
        var notes = Folder();
        File.WriteAllText(Path.Combine(notes, "readme.md"), Text);
        var (window, main, appSession) = Show();
        await main.ShowFolderAsync(notes);
        await MainViewTests.SettledAsync(main);
        var workspace = Assert.IsType<WorkspacePage>(main.Pages.CurrentPage);

        Dialogs.Click(workspace.Rows.Single(r => AutomationProperties.GetName(r) == "readme.md"));
        var page = await ReadAsync(main);

        Assert.Equal("readme.md", ((TextBlock)page.Header!).Text);
        Assert.Equal(Text, page.View.Document.Text);
        Assert.True(page.View.PreviewHasOutline);
        Assert.Same(page.View, main.ActiveDocument);
        Assert.Equal(Path.Combine(notes, "readme.md"), appSession.Settings.RecentDocuments[0].Path);

        await main.Pages.PopAsync();
        await MainViewTests.SettledAsync(main);
        Assert.Same(workspace, main.Pages.CurrentPage);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The reading page offers no pin for the table of contents, and leaves the desktop's setting as it was")]
    public async Task OutlineNotPinned()
    {
        var file = Path.Combine(Folder(), "notes.md");
        File.WriteAllText(file, Text);
        var (window, main, appSession) = Show(a => a.Settings.PinOutline = true);

        await main.OpenLocalFileAsync(file);
        var page = await ReadAsync(main);

        Assert.False(page.View.Reader.CanPinOutline);
        Assert.Equal(0, page.View.Reader.ScrollViewer.Bounds.X - OutlineRailWidth(page.View.Reader));
        page.View.Reader.OutlinePinned = true;
        page.View.Reader.OutlinePinned = false;
        Assert.True(appSession.Settings.PinOutline);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A tap on the reader's rail opens the table of contents on a touch screen")]
    public async Task TapOpensOutline()
    {
        var file = Path.Combine(Folder(), "notes.md");
        File.WriteAllText(file, Text);
        var (window, main, _) = Show();
        await main.OpenLocalFileAsync(file);
        var page = await ReadAsync(main);
        await MainViewTests.SettledAsync(main);
        var rail = page.View.Reader.GetVisualDescendants().OfType<Control>().Single(c => c.GetType().Name == "OutlineRail");
        var outline = page.View.Reader.GetVisualDescendants().OfType<Control>().Single(c => c.GetType().Name == "OutlinePanel");
        Assert.False(outline.IsVisible);

        var point = rail.TranslatePoint(new Point(rail.Bounds.Width / 2, rail.Bounds.Height / 2), window)!.Value;
        using (var touch = window.TouchBegin(point))
        {
            Dispatcher.UIThread.RunJobs();
            window.TouchEnd(touch, point);
        }
        Dispatcher.UIThread.RunJobs();

        Assert.True(outline.IsVisible);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A web address from the + menu opens its document on a page named after it")]
    public async Task WebAddress()
    {
        var web = new FakeHttpHandler().Text("https://example.com/docs/notes.md", Text, "text/markdown");
        var (window, main, appSession) = Show(a => a.Http = web.Client());

        main.Home.OpenAddressItem.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Dialogs.All<TextBox>(main.Overlay).Single().Text = "https://example.com/docs/notes.md";
        Dialogs.Click(Dialogs.All<Button>(main.Overlay).Single(b => b.IsDefault));
        var page = await ReadAsync(main);

        Assert.Equal("notes.md", ((TextBlock)page.Header!).Text);
        Assert.Equal(Text, page.View.Document.Text);
        Assert.Equal(new Uri("https://example.com/docs/notes.md"), appSession.Settings.RecentDocuments[0].Address);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A link to another Markdown file opens it on a page of its own, over the one it was in")]
    public async Task LinkOpensPage()
    {
        var notes = Folder();
        File.WriteAllText(Path.Combine(notes, "a.md"), "# A\n\n[B](b.md)\n");
        File.WriteAllText(Path.Combine(notes, "b.md"), "# B\n");
        var web = new FakeHttpHandler().Text("https://example.com/c.md", "# C\n", "text/markdown");
        var (window, main, _) = Show(a => a.Http = web.Client());
        await main.OpenLocalFileAsync(Path.Combine(notes, "a.md"));
        var a = await ReadAsync(main);

        Assert.True(a.View.TryOpenLink(new Uri(Path.Combine(notes, "b.md")), out var opening));
        await opening;
        var b = await ReadAsync(main);
        Assert.NotSame(a, b);
        Assert.Equal("b.md", ((TextBlock)b.Header!).Text);

        Assert.True(b.View.TryOpenLink(new Uri("https://example.com/c.md"), out opening));
        await opening;
        Assert.Equal("# C\n", (await ReadAsync(main)).View.Document.Text);
        Assert.Equal(4, main.Pages.StackDepth);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A recent file that is gone is said so, leaves no page behind and is taken off the list")]
    public async Task GoneRecentFile()
    {
        var gone = Path.Combine(_temp.Path, "gone.md");
        var (window, main, appSession) = Show(a => a.Settings.RecentDocuments.Add(new RecentDocument { Path = gone }));

        var opening = main.OpenRecentDocumentAsync(appSession.Settings.RecentDocuments[0], "gone.md");
        await AnswerAsync(main);
        await opening;
        await MainViewTests.SettledAsync(main);

        Assert.Same(main.Home, main.Pages.CurrentPage);
        Assert.Empty(appSession.Settings.RecentDocuments);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A file of a repository opens from its workspace page, and goes on the recent list without its default branch")]
    public async Task GitHubFile()
    {
        using var github = new FakeGitHub();
        var file = new GitHubFile("octo", "notes", "main", "docs/guide.md");
        github.On("GET repos/octo/notes", """{"name":"notes","owner":{"login":"octo"},"default_branch":"main"}""")
            .On("GET repos/octo/notes/branches?per_page=100&page=1", """[{"name":"main"}]""")
            .Head("octo", "notes", "main", "head1")
            .On("GET repos/octo/notes/git/trees/head1?recursive=1", """{"tree":[{"path":"docs/guide.md","type":"blob"}]}""")
            .File(file, "head1", "blob1", Text);
        var (window, main, appSession) = Show(a =>
        {
            a.Http = new HttpClient(github, disposeHandler: false);
            a.GitHubImageHttp = new FakeHttpHandler().Client();
        });
        await appSession.GitHubSession.SignedInAsync(new GitHubToken("t", null, null, null));
        await main.OpenRepositoryAsync(new GitHubRepository("octo", "notes", null), null);
        await MainViewTests.SettledAsync(main);
        Dialogs.Click(Assert.IsType<WorkspacePage>(main.Pages.CurrentPage).Rows.Single());
        await MainViewTests.SettledAsync(main);

        Dialogs.Click(Assert.IsType<WorkspacePage>(main.Pages.CurrentPage).Rows.Single());
        var page = await ReadAsync(main);

        Assert.Equal(Text, page.View.Document.Text);
        var recent = appSession.Settings.RecentDocuments[0];
        Assert.Equal(file, recent.GitHubFile);
        Assert.True(recent.OnDefaultBranch);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A recent Google Drive file opens on a page of its own")]
    public async Task DriveFile()
    {
        using var drive = new FakeDrive();
        drive.On("GET files/f1", FakeDrive.Item("f1", "plan.md", parent: "d1")).Content("f1", Text);
        var (window, main, appSession) = Show(a =>
        {
            UseDrive(a, drive);
            a.Settings.RecentDocuments.Add(new RecentDocument { DriveFileId = "f1", DriveFileName = "plan.md" });
        });

        await main.OpenRecentDocumentAsync(appSession.Settings.RecentDocuments[0], "plan.md");
        var page = await ReadAsync(main);

        Assert.Equal("plan.md", ((TextBlock)page.Header!).Text);
        Assert.Equal(Text, page.View.Document.Text);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A recent Google Drive file that is not found any more is said so and taken off the list")]
    public async Task GoneDriveFile()
    {
        using var drive = new FakeDrive();
        var (window, main, appSession) = Show(a =>
        {
            UseDrive(a, drive);
            a.Settings.RecentDocuments.Add(new RecentDocument { DriveFileId = "gone", DriveFileName = "old.md" });
        });

        var opening = main.OpenRecentDocumentAsync(appSession.Settings.RecentDocuments[0], "old.md");
        await AnswerAsync(main);
        await opening;
        await MainViewTests.SettledAsync(main);

        Assert.Same(main.Home, main.Pages.CurrentPage);
        Assert.Empty(appSession.Settings.RecentDocuments);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A recent GitHub file opens on a page of its own, and one that is not found any more is taken off the list")]
    public async Task RecentGitHubFile()
    {
        using var github = new FakeGitHub();
        var file = new GitHubFile("octo", "notes", "main", "guide.md");
        github.Head("octo", "notes", "main", "head1").File(file, "head1", "blob1", Text);
        var (window, main, appSession) = Show(a =>
        {
            a.Http = new HttpClient(github, disposeHandler: false);
            a.GitHubImageHttp = new FakeHttpHandler().Client();
            a.Settings.RecentDocuments.Add(new RecentDocument { GitHubOwner = "octo", GitHubRepository = "gone", GitHubBranch = "main", GitHubPath = "old.md" });
            a.Settings.RecentDocuments.Add(new RecentDocument { GitHubOwner = "octo", GitHubRepository = "notes", GitHubBranch = "main", GitHubPath = "guide.md", OnDefaultBranch = true });
        });
        await appSession.GitHubSession.SignedInAsync(new GitHubToken("t", null, null, null));

        var opening = main.OpenRecentDocumentAsync(appSession.Settings.RecentDocuments[0], "old.md");
        await AnswerAsync(main);
        await opening;
        await MainViewTests.SettledAsync(main);
        Assert.Same(main.Home, main.Pages.CurrentPage);
        var recent = Assert.Single(appSession.Settings.RecentDocuments);

        await main.OpenRecentDocumentAsync(recent, "guide.md");
        var page = await ReadAsync(main);
        Assert.Equal(Text, page.View.Document.Text);
        Assert.True(page.OnDefaultBranch);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Links the desktop session opens from the single view go to pages of the main view, not to a window")]
    public async Task SessionOpensHere()
    {
        var file = Path.Combine(Folder(), "notes.md");
        File.WriteAllText(file, Text);
        var web = new FakeHttpHandler().Text("https://example.com/c.md", "# C\n", "text/markdown");
        var (window, main, appSession) = Show(a => a.Http = web.Client());

        await appSession.OpenFileAsync(file, main);
        Assert.Equal(Text, (await ReadAsync(main)).View.Document.Text);
        await appSession.OpenAddressAsync(new Uri("https://example.com/c.md"), main);
        Assert.Equal("# C\n", (await ReadAsync(main)).View.Document.Text);

        Assert.Empty(appSession.Windows);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The main view answers a document view as its frame: one page per document, and nothing for what only a window has")]
    public async Task FrameForViews()
    {
        var file = Path.Combine(Folder(), "notes.md");
        File.WriteAllText(file, Text);
        var (window, main, appSession) = Show();
        IDocumentFrame frame = main;
        await frame.OpenFileHereAsync(file, preview: true);
        var page = await ReadAsync(main);
        var view = page.View;

        Assert.Same(appSession, frame.AppSession);
        Assert.Same(view, frame.ActiveDocument);
        Assert.False(frame.CanPinOutline);
        Assert.False(frame.OffersWelcome);
        Assert.NotNull(frame.StorageProvider);
        Assert.Null(frame.Sidebar.Parent);
        frame.SetMode(DocumentMode.Edit);
        frame.SetMode(DocumentMode.Edit, remember: true);
        Assert.Equal(DocumentMode.Read, frame.Mode);
        frame.ShowTab(view);
        frame.Activate();
        frame.HighlightInSidebar(view.Document);
        frame.OnSplitPreviewChanged();
        frame.OnDocumentReplacing(view, file);
        frame.ShowDocumentState(view);
        frame.OnDocumentSaved(view, file);
        Assert.Equal("notes.md", ((TextBlock)page.Header!).Text);

        await frame.OpenGitHubRepositoryAsync();
        await MainViewTests.SettledAsync(main);
        Assert.IsType<RepositoryPage>(main.Pages.CurrentPage);
        Assert.Same(view, frame.ActiveDocument);

        main.Dispose();
        window.Close();
    }

    /// <summary>How wide the reader's rail is: the text starts right after it unless the table of contents is pinned.</summary>
    private static double OutlineRailWidth(MarkdownReader reader) =>
        reader.GetVisualDescendants().OfType<Control>().Single(c => c.GetType().Name == "OutlineRail").Bounds.Width;

    /// <summary>Waits for the message the main view shows, and closes it.</summary>
    private static async Task AnswerAsync(MainView main)
    {
        for (var i = 0; i < 400 && !main.Overlay.IsShowing; i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
        Assert.True(main.Overlay.IsShowing);
        Dialogs.Click(Dialogs.All<Button>(main.Overlay).Last());
    }

    private static void UseDrive(AppSession appSession, FakeDrive drive)
    {
        var credentials = Task.FromResult<ICredentialStore>(FakeDrive.ConnectedStore());
        appSession.Http = new HttpClient(drive, disposeHandler: false);
        appSession.DriveSession = new PolhemMd.GoogleDrive.DriveSession(credentials, new FakeDriveSignIn(), TimeProvider.System);
    }

    /// <summary>Waits until the page showing is a document's, with its document read.</summary>
    private static async Task<DocumentPage> ReadAsync(MainView main)
    {
        for (var i = 0; i < 400; i++)
        {
            Dispatcher.UIThread.RunJobs();
            if (!main.Pages.IsNavigating && main.Pages.CurrentPage is DocumentPage { View.IsBlank: false } page)
            {
                return page;
            }
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
        throw new TimeoutException("No document was read.");
    }

    private string Folder()
    {
        var folder = Path.Combine(_temp.Path, "notes");
        Directory.CreateDirectory(folder);
        return folder;
    }

    private (Window Window, MainView Main, AppSession AppSession) Show(Action<AppSession>? setUp = null)
    {
        var appSession = new AppSession(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()))
        {
            // No test reaches the web.
            Http = new FakeHttpHandler().Client(),
        };
        setUp?.Invoke(appSession);
        var main = new MainView(appSession);
        var window = new Window { Width = 390, Height = 844, Content = main };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, main, appSession);
    }
}
