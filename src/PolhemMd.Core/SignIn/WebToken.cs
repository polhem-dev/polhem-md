namespace PolhemMd.SignIn;

/// <summary>An access token the sign-in service gave.</summary>
/// <param name="AccessToken">The token sent with each request.</param>
/// <param name="ExpiresAt">When it stops working.</param>
internal sealed record WebToken(string AccessToken, DateTimeOffset ExpiresAt)
{
    // A token this close to its end is renewed before a request, so it does not run out while the request is on its way.
    private static readonly TimeSpan s_margin = TimeSpan.FromMinutes(5);

    /// <summary>Whether the token is about to stop working at <paramref name="now"/>.</summary>
    public bool NeedsRefresh(DateTimeOffset now) => now + s_margin >= ExpiresAt;
}
