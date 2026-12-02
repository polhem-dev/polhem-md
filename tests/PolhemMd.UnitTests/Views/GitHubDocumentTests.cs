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

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "Once signed in to GitHub, a GitHub file opens to edit beside its preview, with the GitHub bar")]
    public async Task OpensToEdit()
    {
        using var github = new FakeGitHub().Head("o", "r", "main", "head1").File(s_file, "head1", "blob1", "# Project\n");
        var workspace = await SignedInWorkspaceAsync(github);
        workspace.Settings.ViewMode = ViewMode.PreviewOnly;
        var window = workspace.NewWindow();

        await workspace.OpenAddressAsync(new Uri(Page), window);

        Assert.NotNull(window.Document.GitHub);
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
        using var github = new FakeGitHub().Head("o", "r", "main", "head2").File(s_file, "head2", "blob1", "# Project\n");
        var workspace = await SignedInWorkspaceAsync(github);
        workspace.GitHubDrafts.Save(new GitHubFileContent(s_file, new DocumentText("# Project\n", false), "blob1", "head1"), "# Project\n\nMore.\n");
        var window = workspace.NewWindow();

        await workspace.OpenAddressAsync(new Uri(Page), window);

        Assert.Equal("# Project\n\nMore.\n", window.Document.Text);
        Assert.True(window.Document.IsDirty);
        // The file is taken as GitHub has it now, which the draft's changes apply to as they did.
        Assert.Equal("head2", window.Document.GitHub!.HeadOid);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Without a GitHub sign-in, a GitHub file opens to read, with a bar that offers to edit it")]
    public async Task OpensToReadWhenSignedOut()
    {
        var workspace = NewWorkspace(new FakeHttpHandler().Text(Raw, "# Project\n").Client());
        var window = workspace.NewWindow();

        await workspace.OpenAddressAsync(new Uri(Page), window);

        Assert.Null(window.Document.GitHub);
        Assert.True(window.Document.IsReadOnly);
        Assert.True(window.ShowsGitHubBar);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A GitHub file the app may not read through GitHub's API still opens to read")]
    public async Task FallsBackToRead()
    {
        var handler = new FakeHttpHandler().Text(Raw, "# Project\n");
        var workspace = NewWorkspace(handler.Client());
        await workspace.GitHubSession.SignedInAsync(new GitHubToken("t", null, null, null));
        var window = workspace.NewWindow();

        await workspace.OpenAddressAsync(new Uri(Page), window);

        Assert.True(window.Document.IsReadOnly);
        Assert.Equal("# Project\n", window.Document.Text);
        Assert.Contains(new Uri(Raw), handler.Requests);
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
