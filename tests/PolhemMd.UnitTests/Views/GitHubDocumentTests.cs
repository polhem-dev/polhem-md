using Avalonia.Headless.XUnit;
using PolhemMd.Credentials;
using PolhemMd.Documents;
using PolhemMd.GitHub;
using PolhemMd.Settings;
using PolhemMd.UnitTests.GitHub;

namespace PolhemMd.UnitTests.Views;

public sealed class GitHubDocumentTests : IDisposable
{
    private const string Page = "https://github.com/o/r/blob/main/README.md";
    private const string Raw = "https://raw.githubusercontent.com/o/r/main/README.md";
    private static readonly GitHubFile s_file = new("o", "r", "main", "README.md");
    private static readonly GitHubRepository s_repository = new("o", "r", true, "main");

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "A GitHub file opened by its address is read only, even when signed in to GitHub, and shows no GitHub bar")]
    public async Task AddressIsReadOnly()
    {
        var handler = new FakeHttpHandler().Text(Raw, "# Project\n");
        var workspace = NewWorkspace(handler.Client());
        await workspace.GitHubSession.SignedInAsync(new GitHubToken("t", null, null, null));
        var window = workspace.NewWindow();

        await workspace.OpenAddressAsync(new Uri(Page), window);

        Assert.Null(window.Document.GitHub);
        Assert.True(window.Document.IsReadOnly);
        Assert.False(window.ShowsGitHubBar);
        Assert.Equal("# Project\n", window.Document.Text);
        Assert.Equal([new Uri(Raw)], handler.Requests);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A repository lists the Markdown files of its default branch in the sidebar, with its branches to switch to")]
    public async Task ListsRepository()
    {
        using var github = Repository();
        var workspace = await SignedInWorkspaceAsync(github);
        var window = workspace.NewWindow();

        await window.ListRepositoryAsync(new GitHubRepository("o", "r", null), null);

        Assert.Equal(s_repository, window.Sidebar.Repository);
        Assert.Equal("main", window.Sidebar.Branch);
        Assert.Null(window.Sidebar.Folder);
        Assert.True(window.ShowsSidebar);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A file picked in a repository opens to edit beside its preview, with the GitHub bar")]
    public async Task OpensFromRepository()
    {
        using var github = Repository().File(s_file, "head1", "blob1", "# Project\n");
        var workspace = await SignedInWorkspaceAsync(github);
        workspace.Settings.ViewMode = ViewMode.PreviewOnly;
        var window = workspace.NewWindow();
        await window.ListRepositoryAsync(s_repository, null);

        await window.OpenFromRepositoryAsync("README.md");

        Assert.Equal(s_file, window.Document.GitHub!.File);
        Assert.False(window.Document.IsReadOnly);
        Assert.False(window.Editor.IsReadOnly);
        Assert.Equal(ViewMode.Split, window.ViewMode);
        Assert.True(window.ShowsGitHubBar);
        Assert.Equal("# Project\n", window.Document.Text);
        Assert.False(window.Document.IsDirty);
        // Opening a file to edit leaves the view mode new windows take as it was.
        Assert.Equal(ViewMode.PreviewOnly, workspace.Settings.ViewMode);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Changes kept as a draft come back when the file on GitHub is still the one they were made to")]
    public async Task RestoresDraft()
    {
        using var github = Repository("head2").File(s_file, "head2", "blob1", "# Project\n");
        var workspace = await SignedInWorkspaceAsync(github);
        workspace.GitHubDrafts.Save(new GitHubFileContent(s_file, new DocumentText("# Project\n", false), "blob1", "head1"), "# Project\n\nMore.\n");
        var window = workspace.NewWindow();
        await window.ListRepositoryAsync(s_repository, null);

        await window.OpenFromRepositoryAsync("README.md");

        Assert.Equal("# Project\n\nMore.\n", window.Document.Text);
        Assert.True(window.Document.IsDirty);
        // The file is taken as GitHub has it now, which the draft's changes apply to as they did.
        Assert.Equal("head2", window.Document.GitHub!.HeadOid);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Picking another file of the repository keeps the changes to the one shown as a draft")]
    public async Task KeepsDraftWhenSwitching()
    {
        var other = s_file with { Path = "docs/guide.md" };
        using var github = Repository().File(s_file, "head1", "blob1", "# Project\n").File(other, "head1", "blob2", "# Guide\n");
        var workspace = await SignedInWorkspaceAsync(github);
        var window = workspace.NewWindow();
        await window.ListRepositoryAsync(s_repository, null);
        await window.OpenFromRepositoryAsync("README.md");
        window.Editor.Markdown = "# Project\n\nMore.\n";

        await window.OpenFromRepositoryAsync("docs/guide.md");

        Assert.Equal(other, window.Document.GitHub!.File);
        Assert.Equal("# Project\n\nMore.\n", workspace.GitHubDrafts.Load(s_file)!.Value.Text);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A file on this computer shows no GitHub bar")]
    public void NoBarForFiles()
    {
        var workspace = NewWorkspace(new FakeHttpHandler().Client());
        var window = workspace.NewWindow();

        Assert.False(window.ShowsGitHubBar);
        window.Close();
    }

    private static FakeGitHub Repository(string head = "head1") => new FakeGitHub()
        .On("GET repos/o/r", """{"name":"r","owner":{"login":"o"},"permissions":{"push":true},"default_branch":"main"}""")
        .On("GET repos/o/r/branches?per_page=100&page=1", """[{"name":"main"},{"name":"draft"}]""")
        .Head("o", "r", "main", head)
        .On($"GET repos/o/r/git/trees/{head}?recursive=1", """{"tree":[{"path":"README.md","type":"blob"},{"path":"docs","type":"tree"},{"path":"docs/guide.md","type":"blob"},{"path":"src/a.cs","type":"blob"}],"truncated":false}""");

    private async Task<Workspace> SignedInWorkspaceAsync(FakeGitHub github)
    {
        var workspace = NewWorkspace(new HttpClient(github, disposeHandler: false));
        await workspace.GitHubSession.SignedInAsync(new GitHubToken("t", null, null, null));
        return workspace;
    }

    private Workspace NewWorkspace(HttpClient http)
    {
        var workspace = new Workspace(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        workspace.Settings.ViewMode = ViewMode.Split;
        workspace.Http = http;
        return workspace;
    }
}
