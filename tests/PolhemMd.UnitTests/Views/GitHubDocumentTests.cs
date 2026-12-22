using System.Net;
using Avalonia.Headless.XUnit;
using PolhemMd.Credentials;
using PolhemMd.Documents;
using PolhemMd.GitHub;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.UnitTests.GitHub;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class GitHubDocumentTests : IDisposable
{
    private const string Page = "https://github.com/o/r/blob/main/README.md";
    private const string Raw = "https://raw.githubusercontent.com/o/r/main/README.md";
    private static readonly GitHubFile s_file = new("o", "r", "main", "README.md");
    private static readonly GitHubRepository s_repository = new("o", "r", true, "main");

    /// <summary>A real image of one pixel, which the viewer can decode and draw.</summary>
    private static readonly byte[] s_pixel = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "A GitHub file opened by its address is read only, even when signed in to GitHub, and shows no GitHub bar")]
    public async Task AddressIsReadOnly()
    {
        var handler = new FakeHttpHandler().Text(Raw, "# Project\n");
        var appSession = NewAppSession(handler.Client());
        await ((GitHubSession)appSession.GitHubSession).SignedInAsync(new GitHubToken("t", null, null, null));
        var window = appSession.NewWindow();

        await appSession.OpenAddressAsync(new Uri(Page), window.Workbench);

        Assert.Null(window.Workbench.ActiveDocument.Document.GitHub);
        Assert.True(window.Workbench.ActiveDocument.Document.IsReadOnly);
        Assert.False(window.Workbench.ShowsGitHubPlace);
        Assert.Equal("# Project\n", window.Workbench.ActiveDocument.Document.Text);
        Assert.Equal([new Uri(Raw)], handler.Requests);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A repository lists the Markdown files of its default branch in the sidebar, and the status bar names it with its branch, offering the others to switch to")]
    public async Task ListsRepository()
    {
        using var github = Repository();
        var appSession = await SignedInAppSessionAsync(github);
        var window = appSession.NewWindow();

        await window.Workbench.ListRepositoryAsync(new GitHubRepository("o", "r", null), null);

        Assert.Equal(s_repository, window.Workbench.Sidebar.Repository);
        Assert.Equal("main", window.Workbench.Sidebar.Branch);
        Assert.Null(window.Workbench.Sidebar.Folder);
        Assert.True(window.Workbench.ShowsSidebar);
        Assert.Equal("o/r", window.Workbench.GitHubPlaceText);
        Assert.Equal("main", window.Workbench.GitHubBranchText);
        Assert.Equal(["draft", "main"], window.Workbench.GitHubBranchChoices);
        // Searching all of a repository is not part of this version: its open tabs are searched.
        Assert.Equal(SearchScope.OpenTabs, window.Workbench.SearchPanel.Scope);
        Assert.Equal(Loc.T(nameof(Strings.Search_RepositoryHint)), window.Workbench.SearchPanel.Hint);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A repository opened in place of a folder closes the folder's tabs, keeps a file from elsewhere, and names the repository and branch in the title")]
    public async Task RepositoryReplacesFolder()
    {
        using var github = Repository();
        var appSession = await SignedInAppSessionAsync(github);
        var window = appSession.NewWindow();
        var (inside, outside) = (_temp.File("notes/a.md", "a"), _temp.File("b.md", "b"));
        await window.Workbench.OpenFolderWorkspaceAsync(Path.Combine(_temp.Path, "notes"));
        await window.Workbench.OpenFileHereAsync(inside, preview: false);
        await window.Workbench.OpenFileHereAsync(outside, preview: false);

        await window.Workbench.ListRepositoryAsync(s_repository, null);

        Assert.Equal([Path.GetFullPath(outside)], window.Workbench.Tabs.Select(t => t.DocumentPath));
        Assert.Null(window.Workbench.Sidebar.Folder);
        Assert.Null(window.Workbench.FolderPlaceText);
        Assert.Contains("b.md — o/r (main)", window.Title, StringComparison.Ordinal);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The address of a repository's page dropped on the window opens the repository as its workspace, and is remembered")]
    public async Task DroppedRepositoryOpens()
    {
        using var github = Repository();
        var appSession = await SignedInAppSessionAsync(github);
        var window = appSession.NewWindow();
        var data = new Avalonia.Input.DataTransfer();
        data.Add(Avalonia.Input.DataTransferItem.CreateText("https://github.com/o/r"));

        await window.Workbench.OpenDropped(data)!;

        Assert.Equal("o/r (main)", window.Workbench.Workspace?.Title);
        var recent = Assert.Single(appSession.Settings.RecentWorkspaces);
        Assert.Equal(("o/r", "main", true), (recent.FullName, recent.Branch, recent.OnDefaultBranch));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A file picked in a repository opens to edit beside its preview, with its repository and branch in the status bar and Submit once it changed")]
    public async Task OpensFromRepository()
    {
        using var github = Repository().File(s_file, "head1", "blob1", "# Project\n");
        var appSession = await SignedInAppSessionAsync(github);
        appSession.Settings.Mode = DocumentMode.Read;
        var window = appSession.NewWindow();
        await window.Workbench.ListRepositoryAsync(s_repository, null);

        await window.Workbench.OpenFromRepositoryAsync("README.md", preview: true);

        Assert.Equal(s_file, window.Workbench.ActiveDocument.Document.GitHub!.File);
        Assert.False(window.Workbench.ActiveDocument.Document.IsReadOnly);
        Assert.False(window.Workbench.ActiveDocument.Editor.IsReadOnly);
        Assert.Equal(DocumentMode.Edit, window.Workbench.Mode);
        Assert.True(window.Workbench.ShowsGitHubPlace);
        Assert.Equal("# Project\n", window.Workbench.ActiveDocument.Document.Text);
        Assert.False(window.Workbench.ActiveDocument.Document.IsDirty);
        // Opening a file to edit leaves the view mode new windows take as it was.
        Assert.Equal(DocumentMode.Read, appSession.Settings.Mode);
        Assert.False(window.Workbench.ShowsGitHubSubmit);

        window.Workbench.ActiveDocument.Editor.Markdown = "# Project\n\nMore.\n";
        Assert.True(window.Workbench.ShowsGitHubSubmit);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A GitHub file's own images are read through the API, for the preview and an exported page")]
    public async Task ReadsRepositoryImagesThroughApi()
    {
        using var github = Repository().File(s_file, "head1", "blob1", "# Project\n\n![x](images/x.png)\n");
        var appSession = await SignedInAppSessionAsync(github);
        var images = new FakeHttpHandler().Answer("https://api.github.com/repos/o/r/contents/images/x.png?ref=main", () =>
        {
            var content = new ByteArrayContent([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0x0D, 0x49, 0x48, 0x44, 0x52]);
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/vnd.github.raw");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        });
        appSession.GitHubImageHttp = images.Client();
        var window = appSession.NewWindow();
        await window.Workbench.ListRepositoryAsync(s_repository, null);
        await window.Workbench.OpenFromRepositoryAsync("README.md", preview: true);

        Assert.NotNull(window.Workbench.ActiveDocument.Viewer.ImageLoader);
        var page = await window.Workbench.ActiveDocument.WriteHtmlPageAsync(TestContext.Current.CancellationToken);

        Assert.Contains("data:image/png;base64,", page, StringComparison.Ordinal);
        Assert.DoesNotContain(images.Requests, u => u.Host == "raw.githubusercontent.com");
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Switching branch reads a file without changes again from the new branch, in its tab, and the explorer's picker and the status bar follow")]
    public async Task FollowsBranch()
    {
        var onDraft = s_file with { Branch = "draft" };
        using var github = Repository().File(s_file, "head1", "blob1", "# Project\n")
            .Head("o", "r", "draft", "head9")
            .On("GET repos/o/r/git/trees/head9?recursive=1", """{"tree":[{"path":"README.md","type":"blob"}],"truncated":false}""")
            .File(onDraft, "head9", "blob9", "# Draft\n");
        var appSession = await SignedInAppSessionAsync(github);
        var window = appSession.NewWindow();
        await window.Workbench.ListRepositoryAsync(s_repository, null);
        await window.Workbench.OpenFromRepositoryAsync("README.md", preview: true);
        Assert.Equal("README.md", window.Workbench.Sidebar.SelectedPath);
        Assert.Equal("main", window.Workbench.Sidebar.BranchPickerText);

        window.Workbench.Sidebar.PickBranch("draft");
        await UntilAsync(() => window.Workbench.ActiveDocument.Document.GitHub?.File == onDraft);

        Assert.Single(window.Workbench.Tabs);
        Assert.Equal("# Draft\n", window.Workbench.ActiveDocument.Document.Text);
        Assert.Equal("draft", window.Workbench.Sidebar.BranchPickerText);
        Assert.Equal("draft", window.Workbench.GitHubBranchText);
        Assert.Equal("o/r", window.Workbench.GitHubPlaceText);
        Assert.Equal("README.md", window.Workbench.Sidebar.SelectedPath);
        Assert.Equal([null], window.Workbench.TabBranchMarks);
        Assert.Equal(["draft", "main"], window.Workbench.Sidebar.FilterBranches(string.Empty));
        Assert.Equal(["draft"], window.Workbench.Sidebar.FilterBranches("DR"));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Switching to a branch that does not have a file closes its tab, with a note in the status bar")]
    public async Task ClosesMissingOnBranch()
    {
        using var github = Repository().File(s_file, "head1", "blob1", "# Project\n")
            .Head("o", "r", "draft", "head9")
            .On("GET repos/o/r/git/trees/head9?recursive=1", """{"tree":[{"path":"other.md","type":"blob"}],"truncated":false}""");
        var appSession = await SignedInAppSessionAsync(github);
        var window = appSession.NewWindow();
        await window.Workbench.ListRepositoryAsync(s_repository, null);
        await window.Workbench.OpenFromRepositoryAsync("README.md", preview: false);

        await window.Workbench.SwitchBranchAsync("draft");

        Assert.True(Assert.Single(window.Workbench.Tabs).IsBlank);
        Assert.Equal(Loc.F(nameof(Strings.Branch_Closed), "draft", "README.md"), window.Workbench.StatusText);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A file with changes not yet submitted stays on its branch when the workspace switches, marked with that branch")]
    public async Task DraftStaysOnBranch()
    {
        using var github = Repository().File(s_file, "head1", "blob1", "# Project\n")
            .Head("o", "r", "draft", "head9")
            .On("GET repos/o/r/git/trees/head9?recursive=1", """{"tree":[{"path":"README.md","type":"blob"}],"truncated":false}""");
        var appSession = await SignedInAppSessionAsync(github);
        var window = appSession.NewWindow();
        await window.Workbench.ListRepositoryAsync(s_repository, null);
        await window.Workbench.OpenFromRepositoryAsync("README.md", preview: false);
        window.Workbench.ActiveDocument.Editor.Markdown = "# Project\n\nMore.\n";

        await window.Workbench.SwitchBranchAsync("draft");

        Assert.Equal(s_file, window.Workbench.ActiveDocument.Document.GitHub!.File);
        Assert.Equal("# Project\n\nMore.\n", window.Workbench.ActiveDocument.Document.Text);
        Assert.Equal(["main"], window.Workbench.TabBranchMarks);
        Assert.Null(window.Workbench.Sidebar.SelectedPath);
        Assert.Equal("o/r · main", window.Workbench.GitHubPlaceText);
        window.Workbench.ActiveDocument.Editor.Markdown = "# Project\n";
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Changes kept as a draft come back when the file on GitHub is still the one they were made to")]
    public async Task RestoresDraft()
    {
        using var github = Repository("head2").File(s_file, "head2", "blob1", "# Project\n");
        var appSession = await SignedInAppSessionAsync(github);
        appSession.GitHubDrafts.Save(new GitHubFileContent(s_file, new DocumentText("# Project\n", false), "blob1", "head1"), "# Project\n\nMore.\n");
        var window = appSession.NewWindow();
        await window.Workbench.ListRepositoryAsync(s_repository, null);

        await window.Workbench.OpenFromRepositoryAsync("README.md", preview: true);

        Assert.Equal("# Project\n\nMore.\n", window.Workbench.ActiveDocument.Document.Text);
        Assert.True(window.Workbench.ActiveDocument.Document.IsDirty);
        // The file is taken as GitHub has it now, which the draft's changes apply to as they did.
        Assert.Equal("head2", window.Workbench.ActiveDocument.Document.GitHub!.HeadOid);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Picking another file of the repository leaves a changed one in its tab, and opens the file in the preview tab")]
    public async Task KeepsChangedTab()
    {
        var other = s_file with { Path = "docs/guide.md" };
        using var github = Repository().File(s_file, "head1", "blob1", "# Project\n").File(other, "head1", "blob2", "# Guide\n");
        var appSession = await SignedInAppSessionAsync(github);
        var window = appSession.NewWindow();
        await window.Workbench.ListRepositoryAsync(s_repository, null);
        await window.Workbench.OpenFromRepositoryAsync("README.md", preview: true);
        window.Workbench.ActiveDocument.Editor.Markdown = "# Project\n\nMore.\n";

        var changed = window.Workbench.ActiveDocument;

        await window.Workbench.OpenFromRepositoryAsync("docs/guide.md", preview: true);

        Assert.Equal(other, window.Workbench.ActiveDocument.Document.GitHub!.File);
        Assert.Equal(2, window.Workbench.Tabs.Count);
        Assert.Equal("# Project\n\nMore.\n", changed.Document.Text);
        Assert.False(changed.IsPreview);
        Assert.True(window.Workbench.ActiveDocument.IsPreview);

        window.Close();
    }

    [AvaloniaFact(DisplayName = "Submitting commits the changes to the file's branch, and the draft goes")]
    public async Task SubmitsDirectly()
    {
        using var github = Repository().File(s_file, "head1", "blob1", "# Project\n")
            .On("GET repos/o/r/rules/branches/main", "[]")
            .Commit("head2")
            .On(FakeGitHub.ContentsKey(s_file, "head2"), """{"type":"file","sha":"blob2"}""");
        var (appSession, window) = await OpenedAsync(github);
        window.Workbench.ActiveDocument.Editor.Markdown = "# Project\n\nMore.\n";

        var saving = window.Workbench.ActiveDocument.SaveAsync();
        var dialog = await Dialogs.NextAsync(window);
        await Dialogs.ClickAsync(window, dialog, Loc.F(nameof(Strings.GitHub_CommitTo), "main"));

        Assert.True(await saving);
        Assert.False(window.Workbench.ActiveDocument.Document.IsDirty);
        Assert.Equal("head2", window.Workbench.ActiveDocument.Document.GitHub!.HeadOid);
        Assert.Null(appSession.GitHubDrafts.Load(s_file));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A branch that takes changes through pull requests gets one, and the file moves to its branch")]
    public async Task SubmitsPullRequest()
    {
        var branch = s_file.On("o", "r", "polhem-md/update-readme");
        using var github = Repository().File(s_file, "head1", "blob1", "# Project\n")
            .On("GET repos/o/r/rules/branches/main", """[{"type":"pull_request"}]""")
            .On("POST repos/o/r/git/refs", HttpStatusCode.Created, "{}")
            .Commit("head2")
            .On(FakeGitHub.ContentsKey(branch, "head2"), """{"type":"file","sha":"blob2"}""")
            .On("POST repos/o/r/pulls", HttpStatusCode.Created, """{"html_url":"https://github.com/o/r/pull/1"}""");
        var (_, window) = await OpenedAsync(github);
        window.Workbench.ActiveDocument.Editor.Markdown = "# Project\n\nMore.\n";

        var saving = window.Workbench.ActiveDocument.SaveAsync();
        var dialog = await Dialogs.NextAsync(window);
        await Dialogs.ClickAsync(window, dialog, Loc.F(nameof(Strings.GitHub_OpenPullRequestTo), "main"));
        dialog = await Dialogs.NextAsync(window);
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_OK)));

        Assert.True(await saving);
        Assert.Equal(branch, window.Workbench.ActiveDocument.Document.GitHub!.File);
        // The workspace stays on its branch; the file, now on the pull request's branch, is marked with it.
        Assert.Equal("main", window.Workbench.Sidebar.Branch);
        Assert.Equal(["polhem-md/update-readme"], window.Workbench.TabBranchMarks);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "When the file changed on GitHub since it was read, the changes go to a backup and the file is read again")]
    public async Task SubmitConflict()
    {
        using var github = Repository().Head("o", "r", "main", "head1").Head("o", "r", "main", "head2")
            .File(s_file, "head1", "blob1", "# Project\n")
            .File(s_file, "head2", "blob9", "# Changed\n")
            .On("GET repos/o/r/rules/branches/main", "[]")
            .CommitError("STALE_DATA");
        var (appSession, window) = await OpenedAsync(github);
        window.Workbench.ActiveDocument.Editor.Markdown = "# Project\n\nMore.\n";

        var saving = window.Workbench.ActiveDocument.SaveAsync();
        var dialog = await Dialogs.NextAsync(window);
        await Dialogs.ClickAsync(window, dialog, Loc.F(nameof(Strings.GitHub_CommitTo), "main"));
        dialog = await Dialogs.NextAsync(window);
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_OK)));

        Assert.False(await saving);
        Assert.Equal("# Changed\n", window.Workbench.ActiveDocument.Document.Text);
        Assert.False(window.Workbench.ActiveDocument.Document.IsDirty);
        var backup = Assert.Single(Directory.GetFiles(appSession.GitHubDrafts.BackupsFolder));
        Assert.Equal("# Project\n\nMore.\n", File.ReadAllText(backup));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A repository GitHub does not find offers to install the app, and nothing is submitted")]
    public async Task SubmitFails()
    {
        using var github = Repository().File(s_file, "head1", "blob1", "# Project\n");
        var (_, window) = await OpenedAsync(github);
        github.On("GET repos/o/r", HttpStatusCode.NotFound, """{"message":"Not Found"}""");
        window.Workbench.ActiveDocument.Editor.Markdown = "# Project\n\nMore.\n";

        var saving = window.Workbench.ActiveDocument.SaveAsync();
        var dialog = await Dialogs.NextAsync(window);
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_Cancel)));

        Assert.False(await saving);
        Assert.True(window.Workbench.ActiveDocument.Document.IsDirty);
        Assert.False(window.Workbench.ActiveDocument.Editor.IsReadOnly);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A repository that cannot be listed says why, and the sidebar stays as it was")]
    public async Task ListFails()
    {
        using var github = new FakeGitHub();
        var appSession = await SignedInAppSessionAsync(github);
        var window = appSession.NewWindow();
        window.Show();

        var listing = window.Workbench.ListRepositoryAsync(new GitHubRepository("o", "r", null), null);
        var dialog = await Dialogs.NextAsync(window);
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_Cancel)));
        await listing;

        Assert.Null(window.Workbench.Sidebar.Repository);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Open GitHub Repository in the File menu asks which repository to open, and opens it as the workspace in the explorer")]
    public async Task MenuOpensRepository()
    {
        using var github = Repository()
            .On("GET user/installations?per_page=100&page=1", """{"installations":[{"id":1}]}""")
            .On("GET user/installations/1/repositories?per_page=100&page=1", """{"repositories":[{"name":"r","owner":{"login":"o"},"default_branch":"main"}]}""");
        var appSession = await SignedInAppSessionAsync(github);
        var window = appSession.NewWindow();
        window.Show();

        Item(window, nameof(Strings.MenuItem_OpenGitHubRepository)).Command!.Execute(null);
        var dialog = (GitHubRepositoryDialog)await Dialogs.NextAsync(window);
        await UntilAsync(() => dialog.Picker.Repositories.Any());
        dialog.Picker.Pick(0);
        await UntilAsync(() => window.Workbench.Sidebar.Repository is not null);

        Assert.Equal("o/r", window.Workbench.Sidebar.Repository?.FullName);
        Assert.Equal(DocumentWorkbench.PanelFiles, window.Workbench.Panel);
        Assert.Equal(DocumentWorkbench.PanelFiles, window.Workbench.ActivityBar.Marked);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The activity bar switches the sidebar between the explorer and search, and picking the panel shown hides the sidebar")]
    public void ActivityBar()
    {
        var appSession = NewAppSession(new FakeHttpHandler().Client());
        var window = appSession.NewWindow();
        window.Show();

        window.Workbench.ActivityBar.Pick(DocumentWorkbench.PanelSearch);
        Assert.True(window.Workbench.ShowsSidebar);
        Assert.Equal(DocumentWorkbench.PanelSearch, window.Workbench.Panel);
        Assert.Equal(DocumentWorkbench.PanelSearch, window.Workbench.ActivityBar.Marked);

        window.Workbench.ActivityBar.Pick(DocumentWorkbench.PanelFiles);
        Assert.True(window.Workbench.ShowsSidebar);
        Assert.Equal(DocumentWorkbench.PanelFiles, window.Workbench.ActivityBar.Marked);

        window.Workbench.ActivityBar.Pick(DocumentWorkbench.PanelFiles);
        Assert.False(window.Workbench.ShowsSidebar);
        Assert.Null(window.Workbench.ActivityBar.Marked);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Closing a window with changes not yet submitted can keep them as a draft for later")]
    public async Task CloseKeepsDraft()
    {
        using var github = Repository().File(s_file, "head1", "blob1", "# Project\n");
        var (appSession, window) = await OpenedAsync(github);
        window.Workbench.ActiveDocument.Editor.Markdown = "# Project\n\nMore.\n";
        var closed = false;
        window.Closed += (_, _) => closed = true;

        window.Close();
        var dialog = await Dialogs.NextAsync(window);
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.GitHub_KeepDraft)));
        for (var i = 0; i < 100 && !closed; i++)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }

        Assert.True(closed);
        Assert.Equal("# Project\n\nMore.\n", appSession.GitHubDrafts.Load(s_file)!.Value.Text);
    }

    [AvaloniaFact(DisplayName = "A GitHub address that cannot be read says to open its repository instead")]
    public async Task AddressHint()
    {
        var appSession = NewAppSession(new FakeHttpHandler().Client());
        var window = appSession.NewWindow();
        window.Show();

        var opening = appSession.OpenAddressAsync(new Uri(Page), window.Workbench);
        var dialog = await Dialogs.NextAsync(window);
        Assert.Contains(Dialogs.All<Avalonia.Controls.TextBlock>(dialog), t => t.Text?.Contains(Loc.T(nameof(Strings.GitHub_RemoteHint)), StringComparison.Ordinal) == true);
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_OK)));
        await opening;
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A file on this computer shows no GitHub bar")]
    public void NoBarForFiles()
    {
        var appSession = NewAppSession(new FakeHttpHandler().Client());
        var window = appSession.NewWindow();

        Assert.False(window.Workbench.ShowsGitHubPlace);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "An image pasted into a GitHub file waits with its draft, by a name the repository's images folder does not have, and shows in an export")]
    public async Task StagesImage()
    {
        var taken = s_file with { Path = "images/image-20261203-153012.png" };
        using var github = Repository().File(s_file, "head1", "blob1", "# Project\n")
            .On(FakeGitHub.ContentsKey(taken, "head1"), """{"type":"file","sha":"blob9"}""");
        var (appSession, window) = await OpenedAsync(github);
        var view = window.Workbench.ActiveDocument;
        view.ImageTime = () => new DateTime(2026, 12, 3, 15, 30, 12);
        view.Editor.CaretOffset = view.Editor.Markdown!.Length;

        await view.AddImagesAsync([(null, s_pixel)]);

        Assert.Equal("# Project\n![image-20261203-153012-2](images/image-20261203-153012-2.png)", view.Editor.Markdown);
        Assert.Equal(["image-20261203-153012-2.png"], view.Document.PendingImages.Select(i => i.Name));
        Assert.Equal(["image-20261203-153012-2.png"], appSession.GitHubDrafts.LoadImages(s_file).Select(i => i.Name));
        // The image is not in the repository yet, so it comes from the app, not from GitHub.
        var page = await view.WriteHtmlPageAsync(TestContext.Current.CancellationToken);
        Assert.Contains("data:image/png;base64," + Convert.ToBase64String(s_pixel), page, StringComparison.Ordinal);
        Assert.DoesNotContain(github.Keys, k => k.Contains("image-20261203-153012-2", StringComparison.Ordinal) && !k.StartsWith("GET repos/o/r/contents/", StringComparison.Ordinal));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "An image is not added when GitHub cannot say whether its name is taken")]
    public async Task StagingFails()
    {
        var image = s_file with { Path = "images/shot.png" };
        using var github = Repository().File(s_file, "head1", "blob1", "# Project\n")
            .On(FakeGitHub.ContentsKey(image, "head1"), HttpStatusCode.InternalServerError, """{"message":"down"}""");
        var (_, window) = await OpenedAsync(github);
        var view = window.Workbench.ActiveDocument;

        var adding = view.AddImagesAsync([("shot.png", s_pixel)]);
        var dialog = await Dialogs.NextAsync(window);
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_OK)));
        await adding;

        Assert.Equal("# Project\n", view.Editor.Markdown);
        Assert.Empty(view.Document.PendingImages);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Saving a GitHub file as a file on this computer puts its waiting images beside it, and its draft goes")]
    public async Task SavesImagesBesideFile()
    {
        using var github = Repository().File(s_file, "head1", "blob1", "# Project\n");
        var (appSession, window) = await OpenedAsync(github);
        var view = window.Workbench.ActiveDocument;
        view.Editor.CaretOffset = view.Editor.Markdown!.Length;
        await view.AddImagesAsync([("shot.png", s_pixel)]);
        var path = Path.Combine(_temp.Path, "saved", "README.md");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        Assert.True(await view.SaveAsAsync(path));

        Assert.Equal(s_pixel, await File.ReadAllBytesAsync(Path.Combine(_temp.Path, "saved", "images", "shot.png"), TestContext.Current.CancellationToken));
        Assert.Null(view.Document.GitHub);
        Assert.Empty(appSession.GitHubDrafts.LoadImages(s_file));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Submitting commits the images the text links to with it, and they stop waiting")]
    public async Task SubmitsImages()
    {
        using var github = Repository().File(s_file, "head1", "blob1", "# Project\n")
            .On("GET repos/o/r/rules/branches/main", "[]")
            .Commit("head2")
            .On(FakeGitHub.ContentsKey(s_file, "head2"), """{"type":"file","sha":"blob2"}""");
        var (appSession, window) = await OpenedAsync(github);
        var view = window.Workbench.ActiveDocument;
        await view.AddImagesAsync([("kept.png", s_pixel)]);
        await view.AddImagesAsync([("dropped.png", s_pixel)]);
        view.Editor.Markdown = "# Project\n\n![kept](images/kept.png)\n";

        var saving = view.SaveAsync();
        var dialog = await Dialogs.NextAsync(window);
        await Dialogs.ClickAsync(window, dialog, Loc.F(nameof(Strings.GitHub_CommitTo), "main"));

        Assert.True(await saving);
        var additions = github.Bodies("POST graphql").Single()["variables"]!["input"]!["fileChanges"]!["additions"]!.AsArray();
        Assert.Equal(["README.md", "images/kept.png"], additions.Select(a => a!["path"]!.GetValue<string>()));
        Assert.Empty(view.Document.PendingImages);
        Assert.Empty(appSession.GitHubDrafts.LoadImages(s_file));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Images kept with a draft come back with it")]
    public async Task RestoresDraftImages()
    {
        using var github = Repository().File(s_file, "head1", "blob1", "# Project\n");
        var appSession = await SignedInAppSessionAsync(github);
        appSession.GitHubDrafts.Save(new GitHubFileContent(s_file, new DocumentText("# Project\n", false), "blob1", "head1"), "# Project\n![a](images/a.png)\n");
        appSession.GitHubDrafts.SaveImage(s_file, new PastedImage("a.png", s_pixel));
        var window = appSession.NewWindow();
        await window.Workbench.ListRepositoryAsync(s_repository, null);

        await window.Workbench.OpenFromRepositoryAsync("README.md", preview: true);

        Assert.Equal(["a.png"], window.Workbench.ActiveDocument.Document.PendingImages.Select(i => i.Name));
        window.Close();
    }

    private async Task<(AppSession, DocumentWindow)> OpenedAsync(FakeGitHub github)
    {
        var appSession = await SignedInAppSessionAsync(github);
        var window = appSession.NewWindow();
        window.Show();
        await window.Workbench.ListRepositoryAsync(s_repository, null);
        await window.Workbench.OpenFromRepositoryAsync("README.md", preview: true);
        return (appSession, window);
    }

    private static async Task UntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 400 && !condition(); i++)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            await Task.Delay(5);
        }
        Assert.True(condition());
    }

    private static Avalonia.Controls.NativeMenuItem Item(DocumentWindow window, string key) =>
        Flatten(Avalonia.Controls.NativeMenu.GetMenu(window)!).Single(i => i.Header == Loc.T(key));

    private static IEnumerable<Avalonia.Controls.NativeMenuItem> Flatten(Avalonia.Controls.NativeMenu menu) =>
        menu.Items.OfType<Avalonia.Controls.NativeMenuItem>().SelectMany(i => i.Menu is { } sub ? Flatten(sub) : [i]);

    private static FakeGitHub Repository(string head = "head1") => new FakeGitHub()
        .On("GET repos/o/r", """{"name":"r","owner":{"login":"o"},"permissions":{"push":true},"default_branch":"main"}""")
        .On("GET repos/o/r/branches?per_page=100&page=1", """[{"name":"main"},{"name":"draft"}]""")
        .Head("o", "r", "main", head)
        .On($"GET repos/o/r/git/trees/{head}?recursive=1", """{"tree":[{"path":"README.md","type":"blob"},{"path":"docs","type":"tree"},{"path":"docs/guide.md","type":"blob"},{"path":"src/a.cs","type":"blob"}],"truncated":false}""");

    private async Task<AppSession> SignedInAppSessionAsync(FakeGitHub github)
    {
        var appSession = NewAppSession(new HttpClient(github, disposeHandler: false));
        await ((GitHubSession)appSession.GitHubSession).SignedInAsync(new GitHubToken("t", null, null, null));
        return appSession;
    }

    private AppSession NewAppSession(HttpClient http)
    {
        var appSession = new AppSession(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        appSession.Settings.Mode = DocumentMode.Edit;
        appSession.Http = http;
        // A GitHub file's images are read through a client of their own, which no test lets reach the web.
        appSession.GitHubImageHttp = new FakeHttpHandler().Client();
        return appSession;
    }
}
