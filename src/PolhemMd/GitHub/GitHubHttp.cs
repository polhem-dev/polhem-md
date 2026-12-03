using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace PolhemMd.GitHub;

/// <summary>Sends a request to GitHub and reads its JSON answer, within a time limit.</summary>
internal static class GitHubHttp
{
    /// <summary>How long a request may take.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private static readonly ProductInfoHeaderValue s_userAgent =
        new("PolhemMD", typeof(GitHubHttp).Assembly.GetName().Version?.ToString(3) ?? "0");

    /// <summary>The status and the JSON of the answer; an answer that is not JSON reads as an empty object.</summary>
    /// <exception cref="GitHubException">GitHub could not be reached in time.</exception>
    public static async Task<(HttpStatusCode Status, JsonElement Json)> SendAsync(HttpClient http, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.UserAgent.Add(s_userAgent);
        if (request.Headers.Accept.Count == 0)
        {
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        }
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        try
        {
            using var response = await http.SendAsync(request, timeout.Token);
            var body = await response.Content.ReadAsByteArrayAsync(timeout.Token);
            return (response.StatusCode, Parse(body));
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

    /// <summary>The message GitHub gave with an error, or <paramref name="fallback"/> when it gave none.</summary>
    public static string Message(JsonElement json, string fallback) =>
        json.ValueKind == JsonValueKind.Object && json.TryGetProperty("message", out var message) && message.GetString() is { Length: > 0 } text
            ? text
            : fallback;

    /// <summary>The string a property holds, or <see langword="null"/>.</summary>
    public static string? String(JsonElement json, string name) =>
        json.ValueKind == JsonValueKind.Object && json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static JsonElement Parse(byte[] body)
    {
        if (body.Length == 0)
        {
            return EmptyObject();
        }
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return EmptyObject();
        }
    }

    private static JsonElement EmptyObject()
    {
        using var document = JsonDocument.Parse("{}");
        return document.RootElement.Clone();
    }
}
