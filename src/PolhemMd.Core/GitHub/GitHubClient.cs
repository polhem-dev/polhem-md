using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using PolhemMd.Documents;

namespace PolhemMd.GitHub;

/// <summary>
/// The calls the app makes to GitHub as the signed-in user: listing the repositories it may open and their Markdown
/// files, reading a file, committing a change to it, and the branch,
/// fork and pull request a change goes through when it cannot go to the branch directly.
/// </summary>
/// <remarks>
/// Changes are committed with GraphQL's <c>createCommitOnBranch</c>, whose commits GitHub signs; a commit made through the
/// REST contents endpoint is not signed, which a branch that requires signed commits refuses.
/// </remarks>
internal sealed class GitHubClient(HttpClient http, GitHubSession session)
{
    // The property of an account in GitHub's answers that holds its name.
    private const string LoginProperty = "login";

    private const string ApiVersion = "2022-11-28";

    private const string JsonMediaType = "application/json";

    private const int PageSize = 100;

    /// <summary>The most pages of a list read, so a very long one stays quick.</summary>
    private const int MaxPages = 10;

    /// <summary>The commit a branch points to now.</summary>
    /// <exception cref="GitHubException">The branch was not found, or GitHub could not be asked.</exception>
    public async Task<string> BranchHeadAsync(string owner, string repository, string branch, CancellationToken cancellationToken)
    {
        var json = await GetAsync($"repos/{Escape(owner)}/{Escape(repository)}/git/ref/heads/{EscapePath(branch)}", cancellationToken);
        return json.TryGetProperty("object", out var target) && GitHubHttp.String(target, "sha") is { } sha
            ? sha
            : throw new GitHubException(GitHubFailure.NotFound, $"The branch {branch} was not found.");
    }

    /// <summary>
    /// Reads the file as it is in the commit the branch points to now. The branch is read first, so the file and the
    /// commit it is checked against later belong together.
    /// </summary>
    /// <exception cref="GitHubException">The branch or file was not found, or GitHub could not be asked.</exception>
    public async Task<GitHubFileContent> ReadFileAsync(GitHubFile file, CancellationToken cancellationToken)
    {
        var head = await BranchHeadAsync(file.Owner, file.Repository, file.Branch, cancellationToken);
        var json = await GetAsync(ContentsPath(file, head), cancellationToken);
        if (GitHubHttp.String(json, "type") is not "file" || GitHubHttp.String(json, "sha") is not { } sha)
        {
            throw new GitHubException(GitHubFailure.NotFound, $"{file.Path} is not a file.");
        }
        byte[] bytes;
        if (GitHubHttp.String(json, "encoding") == "base64" && GitHubHttp.String(json, "content") is { } content)
        {
            bytes = Convert.FromBase64String(content.Replace("\n", string.Empty, StringComparison.Ordinal));
        }
        else
        {
            // A file over a megabyte comes without its content, which the raw media type then gives.
            bytes = await GetRawAsync(ContentsPath(file, head), cancellationToken);
        }
        if (bytes.Length > RemoteDocumentLoader.MaxBytes)
        {
            throw new GitHubException(GitHubFailure.Other, Localization.Loc.T(nameof(Localization.Strings.Remote_TooLarge)));
        }
        return new GitHubFileContent(file, DocumentFile.Decode(bytes), sha, head);
    }

    /// <summary>The id of the file's content in a commit, or <see langword="null"/> when the commit has no such file.</summary>
    public async Task<string?> FileShaAsync(GitHubFile file, string commit, CancellationToken cancellationToken)
    {
        try
        {
            var json = await GetAsync(ContentsPath(file, commit), cancellationToken);
            return GitHubHttp.String(json, "sha");
        }
        catch (GitHubException ex) when (ex.Failure == GitHubFailure.NotFound)
        {
            return null;
        }
    }

    /// <summary>The repository, with whether the user may write to it.</summary>
    public async Task<GitHubRepository> RepositoryAsync(string owner, string repository, CancellationToken cancellationToken)
    {
        var json = await GetAsync($"repos/{Escape(owner)}/{Escape(repository)}", cancellationToken);
        return ReadRepository(json) ?? new GitHubRepository(owner, repository, null);
    }

    /// <summary>The login of the account signed in.</summary>
    public async Task<string> UserLoginAsync(CancellationToken cancellationToken)
    {
        var json = await GetAsync("user", cancellationToken);
        return GitHubHttp.String(json, LoginProperty) ?? throw new GitHubException(GitHubFailure.Other, "GitHub did not say which account is signed in.");
    }

    /// <summary>
    /// The account a personal access token belongs to, asked with that token before it is kept, so a token GitHub
    /// refuses never signs the user in.
    /// </summary>
    /// <exception cref="GitHubException">
    /// GitHub refused the token (<see cref="GitHubFailure.SignInNeeded"/>), or could not be asked.
    /// </exception>
    public async Task<string> TokenLoginAsync(string token, CancellationToken cancellationToken)
    {
        using var request = Request(HttpMethod.Get, "user", token);
        var (status, json) = await GitHubHttp.SendAsync(http, request, cancellationToken);
        if (status == HttpStatusCode.Unauthorized)
        {
            throw new GitHubException(GitHubFailure.SignInNeeded, GitHubHttp.Message(json, "GitHub did not accept the token."));
        }
        await CheckStatusAsync(status, json);
        return GitHubHttp.String(json, LoginProperty) ?? throw new GitHubException(GitHubFailure.Other, "GitHub did not say which account the token belongs to.");
    }

    /// <summary>
    /// The repositories the signed-in user may read, by name. For a personal access token these are the ones the token
    /// was given; the app's installations are only known to a GitHub App's token.
    /// </summary>
    public async Task<IReadOnlyList<GitHubRepository>> UserRepositoriesAsync(CancellationToken cancellationToken)
    {
        var pages = await GetPagesAsync("user/repos", null, cancellationToken);
        return [.. pages.Select(ReadRepository).OfType<GitHubRepository>().DistinctBy(r => r.FullName, StringComparer.OrdinalIgnoreCase).Order(Comparer<GitHubRepository>.Create((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.FullName, b.FullName)))];
    }

    /// <summary>The accounts and organizations the app is installed on that the signed-in user can see, by name.</summary>
    public async Task<IReadOnlyList<GitHubInstallation>> InstallationsAsync(CancellationToken cancellationToken)
    {
        var installations = new List<GitHubInstallation>();
        foreach (var installation in await GetPagesAsync("user/installations", "installations", cancellationToken))
        {
            if (installation.TryGetProperty("account", out var account) && GitHubHttp.String(account, LoginProperty) is { } login)
            {
                installations.Add(new GitHubInstallation(
                    login,
                    GitHubHttp.String(account, "type") == "Organization",
                    GitHubHttp.String(installation, "repository_selection") == "all"));
            }
        }
        return [.. installations.Order(Comparer<GitHubInstallation>.Create((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Account, b.Account)))];
    }

    /// <summary>
    /// The repositories the user installed the app on and may read, by name. These are the ones the app can open.
    /// </summary>
    public async Task<IReadOnlyList<GitHubRepository>> InstalledRepositoriesAsync(CancellationToken cancellationToken)
    {
        var repositories = new List<GitHubRepository>();
        foreach (var installation in await GetPagesAsync("user/installations", "installations", cancellationToken))
        {
            if (installation.TryGetProperty("id", out var id) && id.TryGetInt64(out var number))
            {
                var pages = await GetPagesAsync($"user/installations/{number}/repositories", "repositories", cancellationToken);
                repositories.AddRange(pages.Select(ReadRepository).OfType<GitHubRepository>());
            }
        }
        return [.. repositories.DistinctBy(r => r.FullName, StringComparer.OrdinalIgnoreCase).Order(Comparer<GitHubRepository>.Create((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.FullName, b.FullName)))];
    }

    /// <summary>The repository's branches, by name.</summary>
    public async Task<IReadOnlyList<string>> BranchesAsync(string owner, string repository, CancellationToken cancellationToken)
    {
        var pages = await GetPagesAsync($"repos/{Escape(owner)}/{Escape(repository)}/branches", null, cancellationToken);
        return [.. pages.Select(b => GitHubHttp.String(b, "name")).OfType<string>().Order(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>
    /// The paths of the Markdown files in a commit. <c>Truncated</c> is set when the repository is too large for GitHub
    /// to list in one answer, and the list then has only part of it.
    /// </summary>
    public async Task<(IReadOnlyList<string> Paths, bool Truncated)> MarkdownPathsAsync(string owner, string repository, string commit, CancellationToken cancellationToken)
    {
        var json = await GetAsync($"repos/{Escape(owner)}/{Escape(repository)}/git/trees/{Escape(commit)}?recursive=1", cancellationToken);
        var paths = json.TryGetProperty("tree", out var tree) && tree.ValueKind == JsonValueKind.Array
            ? tree.EnumerateArray()
                .Where(e => GitHubHttp.String(e, "type") == "blob")
                .Select(e => GitHubHttp.String(e, "path"))
                .OfType<string>()
                .Where(DocumentFile.IsMarkdownFile)
                .ToList()
            : [];
        var truncated = json.TryGetProperty("truncated", out var flag) && flag.ValueKind == JsonValueKind.True;
        return (paths, truncated);
    }

    /// <summary>
    /// Whether a rule of the branch keeps changes from going to it directly: one that requires a pull request, or that
    /// lets no one but those it names update the branch.
    /// </summary>
    /// <remarks>
    /// NOTE: this reads the repository's rulesets only. The older branch protection rules can be read by an admin alone,
    /// so a branch they protect is tried directly, and a refusal then sends the change through a pull request.
    /// </remarks>
    public async Task<bool> BranchNeedsPullRequestAsync(string owner, string repository, string branch, CancellationToken cancellationToken)
    {
        var json = await GetAsync($"repos/{Escape(owner)}/{Escape(repository)}/rules/branches/{EscapePath(branch)}", cancellationToken);
        return json.ValueKind == JsonValueKind.Array
            && json.EnumerateArray().Any(rule => GitHubHttp.String(rule, "type") is "pull_request" or "update");
    }

    /// <summary>
    /// Commits the file's new content to its branch, with the files added beside it, if the branch still points to
    /// <paramref name="expectedHead"/>. Returns the new commit, or <see langword="null"/> when the branch has moved on since.
    /// </summary>
    /// <param name="file">The file.</param>
    /// <param name="expectedHead">The commit the branch has to point to.</param>
    /// <param name="content">The file's new content.</param>
    /// <param name="addedFiles">Other files the commit adds, by their paths in the repository, such as the images pasted into the file.</param>
    /// <param name="message">The commit message.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <exception cref="GitHubException">GitHub refused the commit, or could not be asked.</exception>
    public async Task<string?> CommitAsync(GitHubFile file, string expectedHead, DocumentText content, IReadOnlyDictionary<string, byte[]> addedFiles, string message, CancellationToken cancellationToken)
    {
        const string Mutation = """
            mutation($input: CreateCommitOnBranchInput!) {
              createCommitOnBranch(input: $input) { commit { oid } }
            }
            """;
        var (headline, body) = SplitMessage(message);
        var messageJson = new JsonObject { ["headline"] = headline };
        if (body is not null)
        {
            messageJson["body"] = body;
        }
        var input = new JsonObject
        {
            ["branch"] = new JsonObject { ["repositoryNameWithOwner"] = $"{file.Owner}/{file.Repository}", ["branchName"] = file.Branch },
            ["message"] = messageJson,
            ["expectedHeadOid"] = expectedHead,
            ["fileChanges"] = new JsonObject
            {
                ["additions"] = new JsonArray([
                    new JsonObject { ["path"] = file.Path, ["contents"] = Convert.ToBase64String(DocumentFile.Encode(content)) },
                    .. addedFiles.Select(f => new JsonObject { ["path"] = f.Key, ["contents"] = Convert.ToBase64String(f.Value) }),
                ]),
            },
        };
        var payload = new JsonObject { ["query"] = Mutation, ["variables"] = new JsonObject { ["input"] = input } };
        using var request = await RequestAsync(HttpMethod.Post, "graphql", cancellationToken);
        request.Content = new StringContent(payload.ToJsonString(), Encoding.UTF8, JsonMediaType);
        var (status, json) = await GitHubHttp.SendAsync(http, request, cancellationToken);
        await CheckStatusAsync(status, json);
        if (json.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Array && errors.GetArrayLength() > 0)
        {
            // NOTE: GraphQL reports its errors with a success status, so only the errors list tells them.
            var first = errors[0];
            var reason = GitHubHttp.Message(first, "GitHub refused the commit.");
            return GitHubHttp.String(first, "type") switch
            {
                "STALE_DATA" => null,
                "NOT_FOUND" => throw new GitHubException(GitHubFailure.NotFound, reason),
                "FORBIDDEN" when IsNotInstalled(reason) => throw new GitHubException(GitHubFailure.NotInstalled, reason),
                _ => throw new GitHubException(GitHubFailure.Refused, reason),
            };
        }
        return json.TryGetProperty("data", out var data) && data.TryGetProperty("createCommitOnBranch", out var created)
            && created.TryGetProperty("commit", out var commit) && GitHubHttp.String(commit, "oid") is { } oid
            ? oid
            : throw new GitHubException(GitHubFailure.Other, "GitHub did not say which commit it made.");
    }

    /// <summary>Makes a branch at <paramref name="commit"/>; returns <see langword="false"/> when one by that name exists.</summary>
    public async Task<bool> CreateBranchAsync(string owner, string repository, string branch, string commit, CancellationToken cancellationToken)
    {
        var body = new JsonObject { ["ref"] = $"refs/heads/{branch}", ["sha"] = commit };
        using var request = await RequestAsync(HttpMethod.Post, $"repos/{Escape(owner)}/{Escape(repository)}/git/refs", cancellationToken);
        request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, JsonMediaType);
        var (status, json) = await GitHubHttp.SendAsync(http, request, cancellationToken);
        if (status == HttpStatusCode.UnprocessableEntity && GitHubHttp.Message(json, string.Empty).Contains("already exists", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        await CheckStatusAsync(status, json);
        return true;
    }

    /// <summary>The user's fork of the repository, made when they have none; GitHub may take a moment to fill a new one.</summary>
    public async Task<GitHubRepository> ForkAsync(string owner, string repository, CancellationToken cancellationToken)
    {
        using var request = await RequestAsync(HttpMethod.Post, $"repos/{Escape(owner)}/{Escape(repository)}/forks", cancellationToken);
        request.Content = new StringContent("{}", Encoding.UTF8, JsonMediaType);
        var (status, json) = await GitHubHttp.SendAsync(http, request, cancellationToken);
        await CheckStatusAsync(status, json);
        var forkOwner = json.TryGetProperty("owner", out var ownerJson) ? GitHubHttp.String(ownerJson, LoginProperty) : null;
        return forkOwner is not null && GitHubHttp.String(json, "name") is { } name
            ? new GitHubRepository(forkOwner, name, true)
            : throw new GitHubException(GitHubFailure.Other, "GitHub did not say where the fork is.");
    }

    /// <summary>Opens a pull request and returns its page.</summary>
    /// <param name="file">The file, on the branch the change is to be merged into.</param>
    /// <param name="head">The branch with the change, as <c>branch</c>, or as <c>owner:branch</c> in a fork.</param>
    /// <param name="title">The title.</param>
    /// <param name="body">The description, or <see langword="null"/>.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    public async Task<Uri> CreatePullRequestAsync(GitHubFile file, string head, string title, string? body, CancellationToken cancellationToken)
    {
        var fields = new JsonObject { ["title"] = title, ["head"] = head, ["base"] = file.Branch };
        if (body is not null)
        {
            fields["body"] = body;
        }
        using var request = await RequestAsync(HttpMethod.Post, $"repos/{Escape(file.Owner)}/{Escape(file.Repository)}/pulls", cancellationToken);
        request.Content = new StringContent(fields.ToJsonString(), Encoding.UTF8, JsonMediaType);
        var (status, json) = await GitHubHttp.SendAsync(http, request, cancellationToken);
        await CheckStatusAsync(status, json);
        return Uri.TryCreate(GitHubHttp.String(json, "html_url"), UriKind.Absolute, out var page)
            ? page
            : throw new GitHubException(GitHubFailure.Other, "GitHub did not give the pull request's address.");
    }

    /// <summary>Splits a commit message into its first line and the rest, as Git does.</summary>
    internal static (string Headline, string? Body) SplitMessage(string message)
    {
        var text = message.Replace("\r\n", "\n", StringComparison.Ordinal).Trim();
        var end = text.IndexOf('\n', StringComparison.Ordinal);
        if (end < 0)
        {
            return (text, null);
        }
        var body = text[(end + 1)..].Trim();
        return (text[..end].Trim(), body.Length == 0 ? null : body);
    }

    private static GitHubRepository? ReadRepository(JsonElement json)
    {
        var owner = json.TryGetProperty("owner", out var ownerJson) ? GitHubHttp.String(ownerJson, LoginProperty) : null;
        if (owner is null || GitHubHttp.String(json, "name") is not { } name)
        {
            return null;
        }
        bool? canPush = json.TryGetProperty("permissions", out var permissions) && permissions.TryGetProperty("push", out var push)
            && push.ValueKind is JsonValueKind.True or JsonValueKind.False ? push.GetBoolean() : null;
        return new GitHubRepository(owner, name, canPush, GitHubHttp.String(json, "default_branch"));
    }

    /// <summary>
    /// Reads a list GitHub gives in pages, up to <see cref="MaxPages"/> of them. The list is the answer itself, or the
    /// answer's <paramref name="property"/>.
    /// </summary>
    private async Task<List<JsonElement>> GetPagesAsync(string path, string? property, CancellationToken cancellationToken)
    {
        var items = new List<JsonElement>();
        for (var page = 1; page <= MaxPages; page++)
        {
            var json = await GetAsync($"{path}?per_page={PageSize}&page={page}", cancellationToken);
            var list = json;
            if (property is not null)
            {
                list = json.TryGetProperty(property, out var inner) ? inner : default;
            }
            if (list.ValueKind != JsonValueKind.Array)
            {
                break;
            }
            items.AddRange(list.EnumerateArray());
            if (list.GetArrayLength() < PageSize)
            {
                break;
            }
        }
        return items;
    }

    private static string ContentsPath(GitHubFile file, string commit) =>
        $"repos/{Escape(file.Owner)}/{Escape(file.Repository)}/contents/{EscapePath(file.Path)}?ref={Uri.EscapeDataString(commit)}";

    private async Task<JsonElement> GetAsync(string path, CancellationToken cancellationToken)
    {
        using var request = await RequestAsync(HttpMethod.Get, path, cancellationToken);
        var (status, json) = await GitHubHttp.SendAsync(http, request, cancellationToken);
        await CheckStatusAsync(status, json);
        return json;
    }

    private async Task<byte[]> GetRawAsync(string path, CancellationToken cancellationToken)
    {
        using var request = await RequestAsync(HttpMethod.Get, path, cancellationToken);
        request.Headers.Accept.Clear();
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github.raw+json"));
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(GitHubHttp.Timeout);
        try
        {
            using var response = await http.SendAsync(request, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                await CheckStatusAsync(response.StatusCode, default);
            }
            return await response.Content.ReadAsByteArrayAsync(timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new GitHubException(GitHubFailure.Other, "GitHub did not answer in time.");
        }
        catch (HttpRequestException ex)
        {
            throw new GitHubException(GitHubFailure.Other, ex.Message, ex);
        }
    }

    private async Task<HttpRequestMessage> RequestAsync(HttpMethod method, string path, CancellationToken cancellationToken)
    {
        var token = await session.AccessTokenAsync(cancellationToken);
        return Request(method, path, token);
    }

    private static HttpRequestMessage Request(HttpMethod method, string path, string token)
    {
        var request = new HttpRequestMessage(method, new Uri(GitHubApp.Api, path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        request.Headers.Add("X-GitHub-Api-Version", ApiVersion);
        return request;
    }

    private async Task CheckStatusAsync(HttpStatusCode status, JsonElement json)
    {
        if ((int)status < 400)
        {
            return;
        }
        var message = GitHubHttp.Message(json, $"GitHub answered with error {(int)status}.");
        switch (status)
        {
            case HttpStatusCode.Unauthorized:
                // The token was revoked, or the user uninstalled the app; the user signs in again.
                await session.SignOutAsync();
                throw new GitHubException(GitHubFailure.SignInNeeded, message);
            case HttpStatusCode.Forbidden when IsNotInstalled(message):
                throw new GitHubException(GitHubFailure.NotInstalled, message);
            case HttpStatusCode.Forbidden or HttpStatusCode.Conflict or HttpStatusCode.UnprocessableEntity:
                throw new GitHubException(GitHubFailure.Refused, message);
            case HttpStatusCode.NotFound:
                throw new GitHubException(GitHubFailure.NotFound, message);
            default:
                throw new GitHubException(GitHubFailure.Other, message);
        }
    }

    // GitHub's words when the user may change the repository but the app is not installed on it.
    private static bool IsNotInstalled(string message) =>
        message.Contains("not accessible by integration", StringComparison.OrdinalIgnoreCase);

    private static string Escape(string segment) => Uri.EscapeDataString(segment);

    private static string EscapePath(string path) => string.Join('/', path.Split('/').Select(Escape));
}
