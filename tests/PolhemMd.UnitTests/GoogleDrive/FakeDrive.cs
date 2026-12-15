using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using PolhemMd.Credentials;
using PolhemMd.GoogleDrive;

namespace PolhemMd.UnitTests.GoogleDrive;

/// <summary>
/// Answers the Drive API and Google's token endpoint from a table of method and path, with answers taken in turn when a
/// request repeats, and keeps every request it was sent. It never reaches Google.
/// </summary>
/// <remarks>
/// Keys are <c>GET files/{id}</c> for a file's metadata, <c>GET files/{id} media</c> for its content,
/// <c>PATCH files/{id}</c> for an upload, <c>LIST {folder}</c> for what is in a folder and <c>LIST {folder} {name}</c> for
/// the items of a name in it, <c>POST files</c> for a new folder, <c>POST files upload</c> for a new file,
/// <c>GET about</c> and <c>POST token</c>.
/// </remarks>
internal sealed partial class FakeDrive : HttpMessageHandler
{
    private readonly Dictionary<string, Queue<Func<HttpResponseMessage>>> _answers = new(StringComparer.Ordinal);

    public List<(string Key, byte[]? Body, string? Authorization)> Requests { get; } = [];

    public IEnumerable<string> Keys => Requests.Select(r => r.Key);

    /// <summary>Answers <paramref name="key"/>; the last answer repeats once the others are used.</summary>
    public FakeDrive On(string key, HttpStatusCode status, byte[] body, string mediaType = "application/json")
    {
        if (!_answers.TryGetValue(key, out var queue))
        {
            _answers[key] = queue = [];
        }
        queue.Enqueue(() =>
        {
            var content = new ByteArrayContent(body);
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(mediaType);
            return new HttpResponseMessage(status) { Content = content };
        });
        return this;
    }

    public FakeDrive On(string key, HttpStatusCode status, string json) => On(key, status, Encoding.UTF8.GetBytes(json));

    public FakeDrive On(string key, string json) => On(key, HttpStatusCode.OK, json);

    public FakeDrive Metadata(string id, string name, string revision, bool trashed = false) =>
        On($"GET files/{id}", $$"""{"id":"{{id}}","name":"{{name}}","mimeType":"text/markdown","headRevisionId":"{{revision}}","trashed":{{(trashed ? "true" : "false")}}}""");

    public FakeDrive Content(string id, byte[] bytes) => On($"GET files/{id} media", HttpStatusCode.OK, bytes, "text/markdown");

    public FakeDrive Content(string id, string text) => Content(id, Encoding.UTF8.GetBytes(text));

    /// <summary>A file at <paramref name="revision"/> with <paramref name="text"/> as its content.</summary>
    public FakeDrive File(string id, string name, string revision, string text) => Metadata(id, name, revision).Content(id, text);

    public FakeDrive Uploaded(string id, string name, string revision) =>
        On($"PATCH files/{id}", $$"""{"id":"{{id}}","name":"{{name}}","mimeType":"text/markdown","headRevisionId":"{{revision}}"}""");

    /// <summary>A folder's metadata.</summary>
    public FakeDrive Folder(string id, string name, string? parent = null) =>
        On($"GET files/{id}", Item(id, name, DriveApp.FolderMimeType, null, parent));

    /// <summary>What a listing of the folder gives: <paramref name="items"/>, made with <see cref="Item"/>.</summary>
    public FakeDrive Children(string folderId, params string[] items) =>
        On($"LIST {folderId}", $$"""{"files":[{{string.Join(",", items)}}]}""");

    /// <summary>An item as Drive describes it in a listing or an answer.</summary>
    public static string Item(string id, string name, string mimeType = "text/markdown", string? revision = "rev1", string? parent = null) =>
        $$"""{"id":"{{id}}","name":"{{name}}","mimeType":"{{mimeType}}"{{(revision is null ? "" : $",\"headRevisionId\":\"{revision}\"")}}{{(parent is null ? "" : $",\"parents\":[\"{parent}\"]")}}}""";

    public FakeDrive Account(string email) => On("GET about", $$$"""{"user":{"emailAddress":"{{{email}}}","displayName":"Octo"}}""");

    /// <summary>The bodies uploaded to the file, in order.</summary>
    public List<byte[]> Uploads(string id) => [.. Requests.Where(r => r.Key == $"PATCH files/{id}").Select(r => r.Body!)];

    /// <summary>A store with a connection whose token does not run out.</summary>
    public static InMemoryCredentialStore ConnectedStore(string accessToken = "access-1", string? account = "octo@example.com")
    {
        var store = new InMemoryCredentialStore();
        store.Set(DriveApp.CredentialAccount, new DriveToken(accessToken, null, "refresh-1", null, account).Serialize());
        return store;
    }

    // Turns a listing's query, such as `'f' in parents and name = 'images' and trashed = false`, into its key.
    private static string ListKey(string q)
    {
        var parent = ParentPattern().Match(q).Groups[1].Value;
        var name = NamePattern().Match(q);
        var key = $"LIST {Unquote(parent)}";
        return name.Success ? $"{key} {Unquote(name.Groups[1].Value)}" : key;

        static string Unquote(string value) => EscapePattern().Replace(value, "$1");
    }

    [GeneratedRegex(@"^'((?:[^'\\]|\\.)*)' in parents")]
    private static partial Regex ParentPattern();

    [GeneratedRegex(@"name = '((?:[^'\\]|\\.)*)'")]
    private static partial Regex NamePattern();

    [GeneratedRegex(@"\\(.)")]
    private static partial Regex EscapePattern();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri!;
        var path = uri.AbsolutePath;
        foreach (var prefix in new[] { "/upload/drive/v3/", "/drive/v3/", "/" })
        {
            if (path.StartsWith(prefix, StringComparison.Ordinal))
            {
                path = path[prefix.Length..];
                break;
            }
        }
        var key = $"{request.Method.Method} {Uri.UnescapeDataString(path)}";
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        if (query["alt"] == "media")
        {
            key += " media";
        }
        if (query["uploadType"] == "multipart")
        {
            key += " upload";
        }
        if (request.Method == HttpMethod.Get && path == "files" && query["q"] is { } q)
        {
            key = ListKey(q);
        }
        var body = request.Content is null ? null : await request.Content.ReadAsByteArrayAsync(cancellationToken);
        Requests.Add((key, body, request.Headers.Authorization?.ToString()));
        if (!_answers.TryGetValue(key, out var queue))
        {
            return new HttpResponseMessage(HttpStatusCode.NotFound)
            {
                Content = new StringContent("""{"error":{"code":404,"message":"File not found."}}""", Encoding.UTF8, "application/json"),
            };
        }
        return queue.Count > 1 ? queue.Dequeue()() : queue.Peek()();
    }
}
