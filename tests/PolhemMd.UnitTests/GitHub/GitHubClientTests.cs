using System.Net;
using System.Text;
using PolhemMd.Credentials;
using PolhemMd.Documents;
using PolhemMd.GitHub;

namespace PolhemMd.UnitTests.GitHub;

public sealed class GitHubClientTests : IDisposable
{
    private static readonly GitHubFile s_file = new("octo", "notes", "main", "docs/a.md");

    private readonly FakeGitHub _github = new();

    public void Dispose() => _github.Dispose();

    [Fact(DisplayName = "A file is read at the commit its branch points to, with its byte order mark and line endings")]
    public async Task ReadsFile()
    {
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("# Title\r\nText\r\n")).ToArray();
        _github.Head("octo", "notes", "main", "head1")
            .On(FakeGitHub.ContentsKey(s_file, "head1"), $$"""{"type":"file","sha":"blob1","encoding":"base64","content":"{{Convert.ToBase64String(bytes)}}"}""");

        var content = await _github.SignedInClient().ReadFileAsync(s_file, TestContext.Current.CancellationToken);

        Assert.Equal("# Title\r\nText\r\n", content.Text.Text);
        Assert.True(content.Text.HasByteOrderMark);
        Assert.Equal("blob1", content.BlobSha);
        Assert.Equal("head1", content.HeadOid);
        Assert.Equal(["GET repos/octo/notes/git/ref/heads/main", "GET repos/octo/notes/contents/docs/a.md?ref=head1"], _github.Keys);
        Assert.Equal("Bearer token-1", _github.Requests[0].Authorization);
    }

    [Fact(DisplayName = "A folder is not a file to read")]
    public async Task FolderIsNotFile()
    {
        _github.Head("octo", "notes", "main", "head1").On(FakeGitHub.ContentsKey(s_file, "head1"), """[{"type":"file"}]""");

        var ex = await Assert.ThrowsAsync<GitHubException>(() => _github.SignedInClient().ReadFileAsync(s_file, TestContext.Current.CancellationToken));
        Assert.Equal(GitHubFailure.NotFound, ex.Failure);
    }

    [Fact(DisplayName = "A commit sends the file's bytes, the expected head and the message split into headline and body")]
    public async Task CommitBody()
    {
        _github.Commit("new1");

        var oid = await _github.SignedInClient().CommitAsync(s_file, "head1", new DocumentText("Hi\n", true), "Update a.md\n\nWhy it changed.", TestContext.Current.CancellationToken);

        Assert.Equal("new1", oid);
        var input = _github.Bodies("POST graphql").Single()["variables"]!["input"]!;
        Assert.Equal("octo/notes", input["branch"]!["repositoryNameWithOwner"]!.GetValue<string>());
        Assert.Equal("main", input["branch"]!["branchName"]!.GetValue<string>());
        Assert.Equal("head1", input["expectedHeadOid"]!.GetValue<string>());
        Assert.Equal("Update a.md", input["message"]!["headline"]!.GetValue<string>());
        Assert.Equal("Why it changed.", input["message"]!["body"]!.GetValue<string>());
        var addition = input["fileChanges"]!["additions"]![0]!;
        Assert.Equal("docs/a.md", addition["path"]!.GetValue<string>());
        Assert.Equal(DocumentFile.Encode(new DocumentText("Hi\n", true)), Convert.FromBase64String(addition["contents"]!.GetValue<string>()));
    }

    [Theory(DisplayName = "GraphQL's errors, sent with a success status, map to what the app does about them")]
    [InlineData("NOT_FOUND", "Could not resolve", nameof(GitHubFailure.NotFound))]
    [InlineData("FORBIDDEN", "Resource not accessible by integration", nameof(GitHubFailure.NotInstalled))]
    [InlineData("FORBIDDEN", "Protected branch", nameof(GitHubFailure.Refused))]
    [InlineData("UNPROCESSABLE", "Commits must have verified signatures", nameof(GitHubFailure.Refused))]
    public async Task CommitErrors(string type, string message, string failure)
    {
        _github.CommitError(type, message);

        var ex = await Assert.ThrowsAsync<GitHubException>(() => _github.SignedInClient().CommitAsync(s_file, "head1", new DocumentText("x", false), "m", TestContext.Current.CancellationToken));

        Assert.Equal(Enum.Parse<GitHubFailure>(failure), ex.Failure);
        Assert.Equal(message, ex.Message);
    }

    [Fact(DisplayName = "A commit to a branch that moved on returns no commit")]
    public async Task StaleCommit()
    {
        _github.CommitError("STALE_DATA", "Expected branch to point to head1");

        Assert.Null(await _github.SignedInClient().CommitAsync(s_file, "head1", new DocumentText("x", false), "m", TestContext.Current.CancellationToken));
    }

    [Theory(DisplayName = "REST errors map to what the app does about them")]
    [InlineData(HttpStatusCode.NotFound, "Not Found", nameof(GitHubFailure.NotFound))]
    [InlineData(HttpStatusCode.Forbidden, "Resource not accessible by integration", nameof(GitHubFailure.NotInstalled))]
    [InlineData(HttpStatusCode.Forbidden, "Forbidden", nameof(GitHubFailure.Refused))]
    [InlineData(HttpStatusCode.Conflict, "Conflict", nameof(GitHubFailure.Refused))]
    [InlineData(HttpStatusCode.InternalServerError, "Server Error", nameof(GitHubFailure.Other))]
    public async Task RestErrors(HttpStatusCode status, string message, string failure)
    {
        _github.On("GET repos/octo/notes", status, $$"""{"message":"{{message}}"}""");

        var ex = await Assert.ThrowsAsync<GitHubException>(() => _github.SignedInClient().RepositoryAsync("octo", "notes", TestContext.Current.CancellationToken));

        Assert.Equal(Enum.Parse<GitHubFailure>(failure), ex.Failure);
    }

    [Fact(DisplayName = "A token GitHub no longer takes signs the user out")]
    public async Task UnauthorizedSignsOut()
    {
        var store = new InMemoryCredentialStore();
        _github.On("GET repos/octo/notes", HttpStatusCode.Unauthorized, """{"message":"Bad credentials"}""");

        var ex = await Assert.ThrowsAsync<GitHubException>(() => _github.SignedInClient(store).RepositoryAsync("octo", "notes", TestContext.Current.CancellationToken));

        Assert.Equal(GitHubFailure.SignInNeeded, ex.Failure);
        Assert.Null(store.Get(GitHubApp.CredentialAccount));
    }

    [Fact(DisplayName = "The repository says whether the user may write to it")]
    public async Task Repository()
    {
        _github.On("GET repos/octo/notes", """{"name":"notes","owner":{"login":"Octo"},"permissions":{"push":false}}""");

        var repository = await _github.SignedInClient().RepositoryAsync("octo", "notes", TestContext.Current.CancellationToken);

        Assert.Equal(new GitHubRepository("Octo", "notes", false), repository);
    }

    [Theory(DisplayName = "A branch whose rules require a pull request or restrict updates takes changes through a pull request")]
    [InlineData("""[{"type":"pull_request"}]""", true)]
    [InlineData("""[{"type":"update"}]""", true)]
    [InlineData("""[{"type":"required_signatures"},{"type":"deletion"}]""", false)]
    [InlineData("""[]""", false)]
    public async Task BranchRules(string rules, bool needsPullRequest)
    {
        _github.On("GET repos/octo/notes/rules/branches/main", rules);

        Assert.Equal(needsPullRequest, await _github.SignedInClient().BranchNeedsPullRequestAsync("octo", "notes", "main", TestContext.Current.CancellationToken));
    }

    [Fact(DisplayName = "Making a branch that exists says so rather than failing")]
    public async Task BranchExists()
    {
        _github.On("POST repos/octo/notes/git/refs", HttpStatusCode.UnprocessableEntity, """{"message":"Reference already exists"}""");

        Assert.False(await _github.SignedInClient().CreateBranchAsync("octo", "notes", "b", "head1", TestContext.Current.CancellationToken));
        Assert.Equal("refs/heads/b", _github.Bodies("POST repos/octo/notes/git/refs").Single()["ref"]!.GetValue<string>());
    }

    [Theory(DisplayName = "A commit message splits into its first line and the rest")]
    [InlineData("Update a.md", "Update a.md", null)]
    [InlineData("Update a.md\r\n\r\nBecause.\r\nAnd more.", "Update a.md", "Because.\nAnd more.")]
    [InlineData("  Title  \n\n\n", "Title", null)]
    public void SplitsMessage(string message, string headline, string? body) =>
        Assert.Equal((headline, body), GitHubClient.SplitMessage(message));
}
