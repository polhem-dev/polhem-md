using System.Net;
using System.Runtime.InteropServices.JavaScript;
using System.Text.Json;
using Polhem.OAuth2.Wasm;
using PolhemMd.Credentials;
using PolhemMd.Localization;
using PolhemMd.SignIn;

namespace PolhemMd;

/// <summary>
/// The page's way to the sign-in service, through a popup and through <c>main.js</c>
/// (polhem-dev/polhem-md#375); <c>maintainers/auth-service.md</c> describes the service.
/// </summary>
internal static partial class BrowserSignIn
{
    /// <summary>Whether the user lets a sign-in outlive the browser session, as they do the keys.</summary>
    public static bool Keeps() =>
        !string.Equals(BrowserData.Instance.Get(SiteCredentialStore.KeepKey), "false", StringComparison.Ordinal);

    /// <summary>The sign-in to <paramref name="provider"/> for the page at <paramref name="page"/>.</summary>
    public static WebSignIn Create(WebSignInProvider provider, Uri page) => new(
        provider,
        BrowserData.Instance,
        // A page served from this computer uses the service `npm run dev` runs there.
        new Uri(page.IsLoopback ? "http://localhost:8787/" : "https://auth.polhem.dev/"),
        new Uri(page, "_content/Polhem.OAuth2.Wasm/callback.html"),
        (address, callback, cancellationToken) => AuthenticateAsync(provider, address, callback, cancellationToken),
        (address, json, whileMark) => PostAsync(provider, address, json, whileMark),
        Keeps,
        TimeProvider.System);

    private static async Task<Uri> AuthenticateAsync(WebSignInProvider provider, Uri address, Uri callback, CancellationToken cancellationToken)
    {
        try
        {
            return await BrowserPopup.AuthenticateAsync(address, callback, cancellationToken);
        }
        catch (PopupBlockedException ex)
        {
            throw new WebSignInException(signInNeeded: false, Loc.F(nameof(Strings.SignIn_PopupBlocked), provider.Name), ex);
        }
        catch (JSException ex)
        {
            // The popup's script did not load.
            throw new WebSignInException(signInNeeded: false, Loc.T(nameof(Strings.SignIn_ServiceUnavailable)), ex);
        }
    }

    private static async Task<(HttpStatusCode Status, string Body)> PostAsync(WebSignInProvider provider, Uri address, string json, string? whileMark)
    {
        try
        {
            using var answer = JsonDocument.Parse(await PostToAuthService(address.AbsoluteUri, json, provider.MarkKey, whileMark));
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
