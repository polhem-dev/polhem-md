using System.Text.Json;
using Polhem.OAuth2;

namespace PolhemMd.GoogleDrive;

/// <summary>The tokens Google gave for the connected account, when they expire, and which account it is.</summary>
/// <param name="AccessToken">
/// The token sent with each request; empty once the connection stopped working, which keeps the account to reconnect.
/// </param>
/// <param name="ExpiresAt">When the access token stops working, or <see langword="null"/> when Google did not say.</param>
/// <param name="RefreshToken">The token that gets a new access token, or <see langword="null"/> when there is none.</param>
/// <param name="RefreshExpiresAt">
/// When the refresh token stops working. Google sets one while the app's consent screen is in testing, seven days after
/// the consent (polhem-dev/polhem-md#157).
/// </param>
/// <param name="Account">The account's email address, as Drive gave it, or <see langword="null"/> when it could not be read.</param>
internal sealed record DriveToken(string AccessToken, DateTimeOffset? ExpiresAt, string? RefreshToken, DateTimeOffset? RefreshExpiresAt, string? Account)
{
    // A token this close to its end is refreshed before a request, so it does not run out while the request is on its way.
    private static readonly TimeSpan s_margin = TimeSpan.FromMinutes(5);

    /// <summary>Whether the connection stopped working, so the user reconnects.</summary>
    public bool NeedsReconnect => AccessToken.Length == 0;

    /// <summary>Whether the access token is about to stop working at <paramref name="now"/>.</summary>
    public bool NeedsRefresh(DateTimeOffset now) => ExpiresAt is { } expires && now + s_margin >= expires;

    /// <summary>Whether a refresh can still be asked for at <paramref name="now"/>.</summary>
    public bool CanRefresh(DateTimeOffset now) => RefreshToken is not null && (RefreshExpiresAt is not { } end || now < end);

    /// <summary>The same account with no tokens, kept to show the user what to reconnect.</summary>
    public DriveToken RanOut() => new(string.Empty, null, null, null, Account);

    /// <summary>
    /// The tokens of a token response, which gives lifetimes from <paramref name="now"/>. A refresh response carries no
    /// refresh token, so <paramref name="earlier"/>'s is kept, with its end.
    /// </summary>
    public static DriveToken FromResponse(TokenResponse response, DateTimeOffset now, DriveToken? earlier = null)
    {
        var refreshExpires = RefreshSeconds(response.RawJson) is { } seconds ? now.AddSeconds(seconds) : (DateTimeOffset?)null;
        return response.RefreshToken is { Length: > 0 } refresh
            ? new DriveToken(response.AccessToken, now + response.ExpiresIn, refresh, refreshExpires, earlier?.Account)
            : new DriveToken(response.AccessToken, now + response.ExpiresIn, earlier?.RefreshToken, earlier?.RefreshExpiresAt, earlier?.Account);
    }

    public string Serialize() => JsonSerializer.Serialize(this, DriveJsonContext.Default.DriveToken);

    /// <summary>The tokens kept by <see cref="Serialize"/>, or <see langword="null"/> when the text is not such tokens.</summary>
    public static DriveToken? Deserialize(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }
        try
        {
            return JsonSerializer.Deserialize(text, DriveJsonContext.Default.DriveToken) is { AccessToken: not null } token ? token : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static long? RefreshSeconds(string? rawJson)
    {
        if (string.IsNullOrEmpty(rawJson))
        {
            return null;
        }
        try
        {
            using var document = JsonDocument.Parse(rawJson);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("refresh_token_expires_in", out var value)
                && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var seconds)
                ? seconds
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
