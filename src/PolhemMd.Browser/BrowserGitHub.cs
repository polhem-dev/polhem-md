using System.Net;
using System.Runtime.InteropServices.JavaScript;
using System.Text.Json;
using Polhem.OAuth2.Wasm;
using PolhemMd.Credentials;
using PolhemMd.GitHub;
using PolhemMd.Localization;

namespace PolhemMd;

/// <summary>
/// The page's way to the GitHub sign-in service, through a popup and through <c>main.js</c>
/// (polhem-dev/polhem-md#379); <c>maintainers/auth-service.md</c> describes the service.
/// </summary>
internal static partial class BrowserGitHub
{
    /// <summary>The sign-in to GitHub for the page at <paramref name="page"/>.</summary>
    public static GitHubWebSession CreateSession(Uri page) => new(
        BrowserData.Instance,
        // A page served from this computer uses the service `npm run dev` runs there.
        new Uri(page.IsLoopback ? "http://localhost:8787/" : "https://auth.polhem.dev/"),
        new Uri(page, "_content/Polhem.OAuth2.Wasm/callback.html"),
        AuthenticateAsync,
        PostAsync,
        () => !string.Equals(BrowserData.Instance.Get(SiteCredentialStore.KeepKey), "false", StringComparison.Ordinal),
        TimeProvider.System);

    private static async Task<Uri> AuthenticateAsync(Uri address, Uri callback, CancellationToken cancellationToken)
    {
        try
        {
            return await BrowserPopup.AuthenticateAsync(address, callback, cancellationToken);
        }
        catch (PopupBlockedException ex)
        {
            throw new GitHubException(GitHubFailure.Other, Loc.T(nameof(Strings.GitHub_PopupBlocked)), ex);
        }
        catch (JSException ex)
        {
            // The popup's script did not load.
            throw new GitHubException(GitHubFailure.Other, Loc.T(nameof(Strings.GitHub_ServiceUnavailable)), ex);
        }
    }

    private static async Task<(HttpStatusCode Status, string Body)> PostAsync(Uri address, string json, string? whileMark)
    {
        try
        {
            using var answer = JsonDocument.Parse(await PostToAuthService(address.AbsoluteUri, json, GitHubWebSession.MarkKey, whileMark));
            return ((HttpStatusCode)answer.RootElement.GetProperty("status").GetInt32(), answer.RootElement.GetProperty("body").GetString() ?? string.Empty);
        }
        catch (JSException ex)
        {
            throw new HttpRequestException(ex.Message, ex);
        }
    }

    [JSImport("postToAuthService", "main.js")]
    private static partial Task<string> PostToAuthService(string address, string json, string markKey, string? whileMark);
}
