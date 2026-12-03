using System.Net;
using PolhemMd.Documents;
using PolhemMd.GitHub;

namespace PolhemMd.UnitTests.GitHub;

public sealed class GitHubSubmitterTests : IDisposable
{
    private static readonly GitHubFile s_file = new("octo", "notes", "main", "docs/Read Me.md");
    private static readonly GitHubFileContent s_original = new(s_file, new DocumentText("old\n", false), "blob1", "head1");
    private static readonly DocumentText s_text = new("new\n", false);
    private static readonly Dictionary<string, byte[]> s_noFiles = [];

    private readonly FakeGitHub _github = new();

    private GitHubSubmitter Submitter() => new(_github.SignedInClient(), (_, _) => Task.CompletedTask);

    private static GitHubSubmitPlan Direct => new(Direct: true, Fork: false, "polhem-md/update-read-me");

    public void Dispose() => _github.Dispose();

    [Fact(DisplayName = "The plan commits directly when the user may write and no rule asks for a pull request")]
    public async Task PlansDirect()
    {
        _github.On("GET repos/octo/notes", """{"name":"notes","owner":{"login":"octo"},"permissions":{"push":true}}""")
            .On("GET repos/octo/notes/rules/branches/main", "[]");

        var plan = await Submitter().PlanAsync(s_file, TestContext.Current.CancellationToken);

        Assert.Equal(Direct, plan);
    }

    [Fact(DisplayName = "The plan opens a pull request when a rule of the branch asks for one")]
    public async Task PlansPullRequest()
    {
        _github.On("GET repos/octo/notes", """{"name":"notes","owner":{"login":"octo"},"permissions":{"push":true}}""")
            .On("GET repos/octo/notes/rules/branches/main", """[{"type":"pull_request"}]""");

        var plan = await Submitter().PlanAsync(s_file, TestContext.Current.CancellationToken);

        Assert.False(plan.Direct);
        Assert.False(plan.Fork);
    }

    [Fact(DisplayName = "The plan goes through a fork when the user may not write to the repository")]
    public async Task PlansFork()
    {
        _github.On("GET repos/octo/notes", """{"name":"notes","owner":{"login":"octo"},"permissions":{"push":false}}""");

        var plan = await Submitter().PlanAsync(s_file, TestContext.Current.CancellationToken);

        Assert.False(plan.Direct);
        Assert.True(plan.Fork);
    }

    [Fact(DisplayName = "A direct change is committed to the branch at the commit the file was read from")]
    public async Task CommitsDirectly()
    {
        _github.Commit("head2").On(FakeGitHub.ContentsKey(s_file, "head2"), """{"type":"file","sha":"blob2"}""");

        var result = await Submitter().SubmitAsync(s_original, s_text, s_noFiles, "Update", Direct, "unused", TestContext.Current.CancellationToken);

        Assert.Equal(GitHubSubmitOutcome.Committed, result.Outcome);
        Assert.Equal(new GitHubFileContent(s_file, s_text, "blob2", "head2"), result.Content);
        Assert.Equal("head1", _github.Bodies("POST graphql").Single()["variables"]!["input"]!["expectedHeadOid"]!.GetValue<string>());
    }

    [Fact(DisplayName = "When other files changed on the branch, the commit is made again on its new head")]
    public async Task RetriesWhenOtherFilesChanged()
    {
        _github.CommitError("STALE_DATA").Commit("head3")
            .Head("octo", "notes", "main", "head2")
            .On(FakeGitHub.ContentsKey(s_file, "head2"), """{"type":"file","sha":"blob1"}""")
            .On(FakeGitHub.ContentsKey(s_file, "head3"), """{"type":"file","sha":"blob3"}""");

        var result = await Submitter().SubmitAsync(s_original, s_text, s_noFiles, "Update", Direct, "unused", TestContext.Current.CancellationToken);

        Assert.Equal(GitHubSubmitOutcome.Committed, result.Outcome);
        Assert.Equal("head3", result.Content!.HeadOid);
        Assert.Equal(["head1", "head2"], _github.Bodies("POST graphql").Select(b => b["variables"]!["input"]!["expectedHeadOid"]!.GetValue<string>()));
    }

    [Fact(DisplayName = "When the file itself changed on GitHub, the change is a conflict and nothing is committed")]
    public async Task ConflictWhenFileChanged()
    {
        _github.CommitError("STALE_DATA")
            .Head("octo", "notes", "main", "head2")
            .On(FakeGitHub.ContentsKey(s_file, "head2"), """{"type":"file","sha":"blob2"}""");

        var result = await Submitter().SubmitAsync(s_original, s_text, s_noFiles, "Update", Direct, "unused", TestContext.Current.CancellationToken);

        Assert.Equal(GitHubSubmitOutcome.Conflict, result.Outcome);
        Assert.Null(result.Content);
        Assert.Single(_github.Bodies("POST graphql"));
    }

    [Fact(DisplayName = "A file deleted on GitHub since it was read is a conflict too")]
    public async Task ConflictWhenFileDeleted()
    {
        _github.CommitError("STALE_DATA").Head("octo", "notes", "main", "head2");

        var result = await Submitter().SubmitAsync(s_original, s_text, s_noFiles, "Update", Direct, "unused", TestContext.Current.CancellationToken);

        Assert.Equal(GitHubSubmitOutcome.Conflict, result.Outcome);
    }

    [Fact(DisplayName = "A pull request's branch starts where the file was read, takes the commit, and the pull request opens into the file's branch")]
    public async Task OpensPullRequest()
    {
        var branch = new GitHubFile("octo", "notes", "polhem-md/update-read-me", s_file.Path);
        _github.On("POST repos/octo/notes/git/refs", HttpStatusCode.Created, "{}")
            .Commit("head2")
            .On(FakeGitHub.ContentsKey(branch, "head2"), """{"type":"file","sha":"blob2"}""")
            .On("POST repos/octo/notes/pulls", HttpStatusCode.Created, """{"html_url":"https://github.com/octo/notes/pull/7"}""");
        var plan = new GitHubSubmitPlan(Direct: false, Fork: false, "polhem-md/update-read-me");

        var result = await Submitter().SubmitAsync(s_original, s_text, s_noFiles, "Update Read Me.md\n\nBecause.", plan, "polhem-md/update-read-me", TestContext.Current.CancellationToken);

        Assert.Equal(GitHubSubmitOutcome.PullRequestOpened, result.Outcome);
        Assert.Equal(new Uri("https://github.com/octo/notes/pull/7"), result.Page);
        Assert.Equal(new GitHubFileContent(branch, s_text, "blob2", "head2"), result.Content);
        Assert.False(result.WasRefusedDirectly);
        Assert.Equal("head1", _github.Bodies("POST repos/octo/notes/git/refs").Single()["sha"]!.GetValue<string>());
        var pull = _github.Bodies("POST repos/octo/notes/pulls").Single();
        Assert.Equal("Update Read Me.md", pull["title"]!.GetValue<string>());
        Assert.Equal("Because.", pull["body"]!.GetValue<string>());
        Assert.Equal("polhem-md/update-read-me", pull["head"]!.GetValue<string>());
        Assert.Equal("main", pull["base"]!.GetValue<string>());
    }

    [Fact(DisplayName = "A branch name taken gets a number after it")]
    public async Task NumbersTakenBranch()
    {
        _github.On("POST repos/octo/notes/git/refs", HttpStatusCode.UnprocessableEntity, """{"message":"Reference already exists"}""")
            .On("POST repos/octo/notes/git/refs", HttpStatusCode.Created, "{}")
            .Commit("head2")
            .On(FakeGitHub.ContentsKey(s_file.On("octo", "notes", "fix-2"), "head2"), """{"type":"file","sha":"blob2"}""")
            .On("POST repos/octo/notes/pulls", HttpStatusCode.Created, """{"html_url":"https://github.com/octo/notes/pull/8"}""");
        var plan = new GitHubSubmitPlan(Direct: false, Fork: false, "fix");

        var result = await Submitter().SubmitAsync(s_original, s_text, s_noFiles, "Update", plan, "fix", TestContext.Current.CancellationToken);

        Assert.Equal("fix-2", result.Content!.File.Branch);
        Assert.Equal(["refs/heads/fix", "refs/heads/fix-2"], _github.Bodies("POST repos/octo/notes/git/refs").Select(b => b["ref"]!.GetValue<string>()));
    }

    [Fact(DisplayName = "A direct commit the branch's protection refuses goes through a pull request instead")]
    public async Task RefusedGoesToPullRequest()
    {
        _github.CommitError("FORBIDDEN", "Changes must be made through a pull request.").Commit("head2")
            .On("POST repos/octo/notes/git/refs", HttpStatusCode.Created, "{}")
            .On(FakeGitHub.ContentsKey(s_file.On("octo", "notes", "polhem-md/update-read-me"), "head2"), """{"type":"file","sha":"blob2"}""")
            .On("POST repos/octo/notes/pulls", HttpStatusCode.Created, """{"html_url":"https://github.com/octo/notes/pull/9"}""");

        var result = await Submitter().SubmitAsync(s_original, s_text, s_noFiles, "Update", Direct, "polhem-md/update-read-me", TestContext.Current.CancellationToken);

        Assert.Equal(GitHubSubmitOutcome.PullRequestOpened, result.Outcome);
        Assert.True(result.WasRefusedDirectly);
    }

    [Fact(DisplayName = "In a fork, the pull request GitHub does not let the app open is opened on GitHub's page")]
    public async Task ForkFallsBackToComparePage()
    {
        var onFork = s_file.On("me", "notes", "polhem-md/update-read-me");
        _github.On("POST repos/octo/notes/forks", HttpStatusCode.Accepted, """{"name":"notes","owner":{"login":"me"}}""")
            .On("POST repos/me/notes/git/refs", HttpStatusCode.NotFound, """{"message":"Not Found"}""")
            .On("POST repos/me/notes/git/refs", HttpStatusCode.Created, "{}")
            .Commit("head2")
            .On(FakeGitHub.ContentsKey(onFork, "head2"), """{"type":"file","sha":"blob2"}""")
            .On("POST repos/octo/notes/pulls", HttpStatusCode.Forbidden, """{"message":"Resource not accessible by integration"}""");
        var plan = new GitHubSubmitPlan(Direct: false, Fork: true, "polhem-md/update-read-me");

        var result = await Submitter().SubmitAsync(s_original, s_text, s_noFiles, "Update", plan, "polhem-md/update-read-me", TestContext.Current.CancellationToken);

        Assert.Equal(GitHubSubmitOutcome.PullRequestToOpen, result.Outcome);
        Assert.Equal(onFork, result.Content!.File);
        Assert.Equal("https://github.com/octo/notes/compare/main...me%3Apolhem-md%2Fupdate-read-me?expand=1", result.Page!.AbsoluteUri);
        Assert.Equal("me/notes", _github.Bodies("POST graphql").Single()["variables"]!["input"]!["branch"]!["repositoryNameWithOwner"]!.GetValue<string>());
    }

    [Theory(DisplayName = "The suggested branch is named after the file, in letters Git takes")]
    [InlineData("docs/Read Me.md", "polhem-md/update-read-me")]
    [InlineData("指南.md", "polhem-md/update-file")]
    [InlineData("v2.0--notes_.md", "polhem-md/update-v2-0-notes")]
    public void SuggestsBranch(string path, string branch) =>
        Assert.Equal(branch, GitHubSubmitter.SuggestBranch(new GitHubFile("o", "r", "main", path)));

    [Theory(DisplayName = "Branch names Git refuses are not taken")]
    [InlineData("fix/readme", true)]
    [InlineData("polhem-md/update-a", true)]
    [InlineData("", false)]
    [InlineData("has space", false)]
    [InlineData("a..b", false)]
    [InlineData("a/.hidden", false)]
    [InlineData("end.lock", false)]
    [InlineData("-start", false)]
    [InlineData("a~1", false)]
    [InlineData("a//b", false)]
    [InlineData("trailing/", false)]
    public void ValidatesBranch(string name, bool valid) => Assert.Equal(valid, GitHubSubmitter.IsValidBranch(name));
}
