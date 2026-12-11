using System.Text.Json;

namespace PolhemMd.GitHub;

/// <summary>The tokens GitHub gave for the signed-in user, and when they expire.</summary>
/// <param name="AccessToken">The token sent with each request.</param>
/// <param name="ExpiresAt">When the access token stops working, or <see langword="null"/> when it does not expire.</param>
/// <param name="RefreshToken">The token that gets a new access token, or <see langword="null"/> when there is none.</param>
/// <param name="RefreshExpiresAt">When the refresh token stops working.</param>
internal sealed record GitHubToken(string AccessToken, DateTimeOffset? ExpiresAt, string? RefreshToken, DateTimeOffset? RefreshExpiresAt)
{
    // A token this close to its end is refreshed before a request, so it does not run out while the request is on its way.
    private static readonly TimeSpan s_margin = TimeSpan.FromMinutes(5);

    /// <summary>Whether the access token is about to stop working at <paramref name="now"/>.</summary>
    public bool NeedsRefresh(DateTimeOffset now) => ExpiresAt is { } expires && now + s_margin >= expires;

    /// <summary>Whether a refresh can still be asked for at <paramref name="now"/>.</summary>
    public bool CanRefresh(DateTimeOffset now) => RefreshToken is not null && (RefreshExpiresAt is not { } end || now < end);

    /// <summary>The tokens in a token response of GitHub, which gives lifetimes in seconds from <paramref name="now"/>.</summary>
    /// <exception cref="GitHubException">The response holds no access token.</exception>
    public static GitHubToken FromResponse(JsonElement response, DateTimeOffset now)
    {
        if (!response.TryGetProperty("access_token", out var access) || access.GetString() is not { Length: > 0 } token)
        {
            throw new GitHubException(GitHubFailure.SignInNeeded, "GitHub gave no access token.");
        }
        return new GitHubToken(
            token,
            Seconds(response, "expires_in") is { } expires ? now.AddSeconds(expires) : null,
            response.TryGetProperty("refresh_token", out var refresh) ? refresh.GetString() : null,
            Seconds(response, "refresh_token_expires_in") is { } refreshExpires ? now.AddSeconds(refreshExpires) : null);
    }

    public string Serialize() => JsonSerializer.Serialize(this, GitHubTokenJsonContext.Default.GitHubToken);

    /// <summary>The tokens kept by <see cref="Serialize"/>, or <see langword="null"/> when the text is not such tokens.</summary>
    public static GitHubToken? Deserialize(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }
        try
        {
            return JsonSerializer.Deserialize(text, GitHubTokenJsonContext.Default.GitHubToken) is { AccessToken.Length: > 0 } token ? token : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static long? Seconds(JsonElement response, string name) =>
        response.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var seconds) ? seconds : null;
}
