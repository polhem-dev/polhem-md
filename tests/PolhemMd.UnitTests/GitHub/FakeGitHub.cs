using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using PolhemMd.Credentials;
using PolhemMd.GitHub;

namespace PolhemMd.UnitTests.GitHub;

/// <summary>
/// Answers GitHub's endpoints from a table of method and path, with answers taken in turn when a request repeats, and
/// keeps every request it was sent.
/// </summary>
internal sealed class FakeGitHub : HttpMessageHandler
{
    private readonly Dictionary<string, Queue<Func<HttpResponseMessage>>> _answers = new(StringComparer.Ordinal);

    public List<(string Key, string? Body, string? Authorization)> Requests { get; } = [];

    /// <summary>Answers <paramref name="key"/>, such as <c>GET repos/o/r</c>; the last answer repeats once the others are used.</summary>
    public FakeGitHub On(string key, HttpStatusCode status, string json)
    {
        if (!_answers.TryGetValue(key, out var queue))
        {
            _answers[key] = queue = new Queue<Func<HttpResponseMessage>>();
        }
        queue.Enqueue(() => new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") });
        return this;
    }

    public FakeGitHub On(string key, string json) => On(key, HttpStatusCode.OK, json);

    /// <summary>Answers <paramref name="key"/> with no answer at all, as when the connection is lost.</summary>
    public FakeGitHub Fail(string key)
    {
        if (!_answers.TryGetValue(key, out var queue))
        {
            _answers[key] = queue = new Queue<Func<HttpResponseMessage>>();
        }
        queue.Enqueue(() => throw new HttpRequestException("The network connection was lost."));
        return this;
    }

    public FakeGitHub Head(string owner, string repository, string branch, string commit) =>
        On($"GET repos/{owner}/{repository}/git/ref/heads/{branch}", $$$"""{"object":{"sha":"{{{commit}}}"}}""");

    public FakeGitHub File(GitHubFile file, string commit, string blob, string text) =>
        On(ContentsKey(file, commit), $$"""{"type":"file","sha":"{{blob}}","encoding":"base64","content":"{{Convert.ToBase64String(Encoding.UTF8.GetBytes(text))}}"}""");

    public FakeGitHub Commit(string oid) =>
        On("POST graphql", $$$$$"""{"data":{"createCommitOnBranch":{"commit":{"oid":"{{{{{oid}}}}}"}}}}""");

    public FakeGitHub CommitError(string type, string message = "refused") =>
        On("POST graphql", $$$"""{"data":{"createCommitOnBranch":null},"errors":[{"type":"{{{type}}}","message":"{{{message}}}"}]}""");

    public static string ContentsKey(GitHubFile file, string commit) =>
        $"GET repos/{file.Owner}/{file.Repository}/contents/{string.Join('/', file.Path.Split('/').Select(Uri.EscapeDataString))}?ref={commit}";

    public IEnumerable<string> Keys => Requests.Select(r => r.Key);

    /// <summary>The JSON body of the requests sent to <paramref name="key"/>.</summary>
    public List<JsonNode> Bodies(string key) => [.. Requests.Where(r => r.Key == key).Select(r => JsonNode.Parse(r.Body!)!)];

    /// <summary>A client of the fake, signed in with a token that does not expire.</summary>
    public GitHubClient SignedInClient(InMemoryCredentialStore? store = null)
    {
        store ??= new InMemoryCredentialStore();
        store.Set(GitHubApp.CredentialAccount, new GitHubToken("token-1", null, null, null).Serialize());
        var http = new HttpClient(this);
        var session = new GitHubSession(Task.FromResult<ICredentialStore>(store), new GitHubSignIn(http, TimeProvider.System), TimeProvider.System);
        return new GitHubClient(http, session);
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var key = $"{request.Method.Method} {request.RequestUri!.PathAndQuery.TrimStart('/')}";
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add((key, body, request.Headers.Authorization?.ToString()));
        if (!_answers.TryGetValue(key, out var queue))
        {
            return new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("""{"message":"Not Found"}""", Encoding.UTF8, "application/json") };
        }
        return queue.Count > 1 ? queue.Dequeue()() : queue.Peek()();
    }
}
