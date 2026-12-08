using Polhem.OAuth2;
using PolhemMd.GoogleDrive;

namespace PolhemMd.UnitTests.GoogleDrive;

/// <summary>Stands in for the browser and Google's token endpoint, and counts how often the browser would have opened.</summary>
internal sealed class FakeDriveSignIn : IDriveSignIn
{
    /// <summary>How each authorization ends; by default it waits until cancelled, as a user who never comes back.</summary>
    public Func<DrivePick, CancellationToken, Task<DriveAuthorization>> Authorize { get; set; } =
        async (_, cancellationToken) =>
        {
            await Task.Delay(Timeout.Infinite, cancellationToken).ContinueWith(_ => { }, TaskScheduler.Default);
            return DriveAuthorization.Cancelled;
        };

    /// <summary>What a refresh gives; by default a new access token for an hour.</summary>
    public Func<string, TokenResponse> Refresh { get; set; } = _ => Response("access-2", refreshToken: null);

    /// <summary>How many times the browser would have opened.</summary>
    public int BrowserOpened { get; private set; }

    /// <summary>What each authorization asked the user to pick, in order.</summary>
    public List<DrivePick> Picks { get; } = [];

    public List<string> Refreshed { get; } = [];

    public Task<DriveAuthorization> AuthorizeAsync(DrivePick pick, CancellationToken cancellationToken)
    {
        BrowserOpened++;
        Picks.Add(pick);
        return Authorize(pick, cancellationToken);
    }

    public Task<TokenResponse> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        Refreshed.Add(refreshToken);
        return Task.FromResult(Refresh(refreshToken));
    }

    public static TokenResponse Response(string accessToken, string? refreshToken = "refresh-new", int expiresIn = 3600, string? rawJson = null) =>
        new(accessToken, "Bearer", TimeSpan.FromSeconds(expiresIn), refreshToken, null, DriveApp.Scope, rawJson ?? "{}");

    public static DriveAuthorization Authorized(params string[] picked) =>
        new(DriveAuthorizationStatus.Authorized, Response("access-new"), picked, null);
}
