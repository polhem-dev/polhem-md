using System.Text.Json;

namespace PolhemMd.GitHub;

/// <summary>
/// Signs the user in to the GitHub App with the device flow: the app shows a code, the user enters it on GitHub, and the
/// app asks until GitHub hands over a token. Also gets a new token with the refresh token.
/// </summary>
internal sealed class GitHubSignIn(HttpClient http, TimeProvider time, Func<TimeSpan, CancellationToken, Task>? delay = null)
{
    // GitHub asks a client that polls too often to add five seconds to its interval.
    private static readonly TimeSpan s_slowDownStep = TimeSpan.FromSeconds(5);

    private readonly Func<TimeSpan, CancellationToken, Task> _delay = delay ?? ((wait, token) => Task.Delay(wait, time, token));

    /// <summary>Asks GitHub for the codes of a new sign-in.</summary>
    /// <exception cref="GitHubException">GitHub could not be reached or refused.</exception>
    public async Task<GitHubDeviceCode> StartAsync(CancellationToken cancellationToken)
    {
        var json = await PostAsync("login/device/code", [new("client_id", GitHubApp.ClientId)], cancellationToken);
        ThrowOnError(json);
        if (GitHubHttp.String(json, "device_code") is not { } deviceCode || GitHubHttp.String(json, "user_code") is not { } userCode
            || !Uri.TryCreate(GitHubHttp.String(json, "verification_uri"), UriKind.Absolute, out var page))
        {
            throw new GitHubException(GitHubFailure.Other, "GitHub did not give a sign-in code.");
        }
        return new GitHubDeviceCode(
            deviceCode,
            userCode,
            page,
            TimeSpan.FromSeconds(Number(json, "interval") ?? 5),
            time.GetUtcNow().AddSeconds(Number(json, "expires_in") ?? 900));
    }

    /// <summary>Waits until the user entered the code on GitHub and returns the token GitHub then gives.</summary>
    /// <remarks>A poll that GitHub does not answer, in time or at all, is not an answer: the wait goes on to the next one.</remarks>
    /// <exception cref="GitHubException">The user declined, or the code ran out before they entered it.</exception>
    /// <exception cref="OperationCanceledException">The sign-in was cancelled.</exception>
    public async Task<GitHubToken> WaitAsync(GitHubDeviceCode code, CancellationToken cancellationToken)
    {
        var interval = code.Interval;
        while (true)
        {
            await _delay(interval, cancellationToken);
            if (time.GetUtcNow() >= code.ExpiresAt)
            {
                throw new GitHubException(GitHubFailure.SignInNeeded, "The sign-in code ran out before it was entered.");
            }
            JsonElement json;
            try
            {
                json = await PostAsync(
                    "login/oauth/access_token",
                    [new("client_id", GitHubApp.ClientId), new("device_code", code.DeviceCode), new("grant_type", "urn:ietf:params:oauth:grant-type:device_code")],
                    cancellationToken);
            }
            catch (GitHubException ex) when (ex.Failure == GitHubFailure.Other)
            {
                // NOTE: The user enters the code in a browser, so on iOS the app is suspended while one of these requests
                // is under way, and it comes back timed out or with the connection lost. The code still holds, so the
                // next poll asks again; it is the code running out that ends the wait.
                continue;
            }
            switch (GitHubHttp.String(json, "error"))
            {
                case null:
                    return GitHubToken.FromResponse(json, time.GetUtcNow());
                case "authorization_pending":
                    continue;
                case "slow_down":
                    interval = Number(json, "interval") is { } seconds ? TimeSpan.FromSeconds(seconds) : interval + s_slowDownStep;
                    continue;
                default:
                    ThrowOnError(json);
                    break;
            }
        }
    }

    /// <summary>Gets a new token with the refresh token, which GitHub then no longer accepts.</summary>
    /// <exception cref="GitHubException">The refresh token ran out or was revoked, so the user signs in again.</exception>
    public async Task<GitHubToken> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        // NOTE: GitHub asks for no client secret when the token came from the device flow, which is why the app has none.
        var json = await PostAsync(
            "login/oauth/access_token",
            [new("client_id", GitHubApp.ClientId), new("grant_type", "refresh_token"), new("refresh_token", refreshToken)],
            cancellationToken);
        ThrowOnError(json);
        return GitHubToken.FromResponse(json, time.GetUtcNow());
    }

    private async Task<JsonElement> PostAsync(string path, KeyValuePair<string, string>[] form, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(GitHubApp.Web, path)) { Content = new FormUrlEncodedContent(form) };
        var (_, json) = await GitHubHttp.SendAsync(http, request, cancellationToken);
        return json;
    }

    private static void ThrowOnError(JsonElement json)
    {
        if (GitHubHttp.String(json, "error") is { } error)
        {
            var description = GitHubHttp.String(json, "error_description") ?? error;
            // Every error of the sign-in endpoints means the user signs in anew: a declined, run-out or bad code or token.
            throw new GitHubException(GitHubFailure.SignInNeeded, description);
        }
    }

    private static long? Number(JsonElement json, string name) =>
        json.ValueKind == JsonValueKind.Object && json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt64(out var number) ? number : null;
}
