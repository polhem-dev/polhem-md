using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using PolhemMd.Credentials;
using PolhemMd.Localization;

namespace PolhemMd.GitHub;

/// <summary>
/// The user's sign-in to GitHub in the web app, which the sign-in service keeps (polhem-dev/polhem-md#375). The page holds
/// the access token in memory only, and the browser's storage has just a mark that GitHub is connected, so the app knows it
/// at start without asking the service. <c>maintainers/auth-service.md</c> says what the service asks of the app.
/// </summary>
/// <param name="storage">Where the mark is kept, which every tab of the browser shares.</param>
/// <param name="service">The sign-in service.</param>
/// <param name="callback">The page on the app's origin that the service sends the popup back to.</param>
/// <param name="authenticate">
/// Opens an address in a popup and returns the address it was sent back to, or throws
/// <see cref="OperationCanceledException"/> when the user closed it.
/// </param>
/// <param name="post">
/// Posts JSON to the service with its cookies, one request at a time across the browser's tabs, and returns the status and
/// the body; throws <see cref="HttpRequestException"/> when the service cannot be reached.
/// </param>
/// <param name="keepsSignIn">Whether the user lets the sign-in outlive the browser session.</param>
/// <param name="time">The clock.</param>
internal sealed class GitHubWebSession(
    ISiteStorage storage,
    Uri service,
    Uri callback,
    Func<Uri, Uri, CancellationToken, Task<Uri>> authenticate,
    Func<Uri, string, Task<(HttpStatusCode Status, string Body)>> post,
    Func<bool> keepsSignIn,
    TimeProvider time) : IGitHubSession, IDisposable
{
    /// <summary>Where the mark is kept: <see cref="Connected"/>, <see cref="SigningOut"/>, or nothing.</summary>
    internal const string MarkKey = "polhem-md.github";

    internal const string Connected = "connected";

    /// <summary>The user signed out, but the service has not been told yet.</summary>
    internal const string SigningOut = "signing-out";

    private readonly SemaphoreSlim _lock = new(1, 1);
    private GitHubToken? _token;

    /// <inheritdoc/>
    public event EventHandler? Changed;

    /// <inheritdoc/>
    public bool ConnectsWithCode => false;

    // Read each time, because another tab may have connected or disconnected since.
    private bool IsConnected => string.Equals(storage.Get(MarkKey), Connected, StringComparison.Ordinal);

    /// <inheritdoc/>
    public Task<bool> IsSignedInAsync() => Task.FromResult(IsConnected);

    /// <inheritdoc/>
    public async Task<string> AccessTokenAsync(CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (!IsConnected)
            {
                _token = null;
                throw new GitHubException(GitHubFailure.SignInNeeded, "Not signed in to GitHub.");
            }
            if (_token is { } token && !token.NeedsRefresh(time.GetUtcNow()))
            {
                return token.AccessToken;
            }
            try
            {
                if (await AskAsync() is { } renewed)
                {
                    _token = renewed;
                    return renewed.AccessToken;
                }
            }
            catch (GitHubException) when (_token is { ExpiresAt: { } expires } && time.GetUtcNow() < expires)
            {
                return _token.AccessToken;
            }
            Forget();
        }
        finally
        {
            _lock.Release();
        }
        Changed?.Invoke(this, EventArgs.Empty);
        throw new GitHubException(GitHubFailure.SignInNeeded, "The GitHub sign-in ran out.");
    }

    /// <inheritdoc/>
    public async Task ConnectAsync(Action<GitHubDeviceCode> showCode, CancellationToken cancellationToken)
    {
        var state = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        // WARNING: nothing may be awaited before this call, or the browser no longer takes the popup for the user's click.
        var answer = await authenticate(new Uri(service, $"github/start?state={state}&keep={(keepsSignIn() ? 1 : 0)}"), callback, cancellationToken);
        var query = Query(answer);
        if (!string.Equals(query.GetValueOrDefault("state"), state, StringComparison.Ordinal))
        {
            throw new GitHubException(GitHubFailure.Other, "The answer does not belong to this sign-in.");
        }
        switch (query.GetValueOrDefault("error"))
        {
            case null:
                break;
            case "access_denied":
                throw new OperationCanceledException("The user declined on GitHub.");
            default:
                throw Unavailable();
        }

        // The service has the sign-in now, so connecting is no longer cancelled.
        await _lock.WaitAsync(CancellationToken.None);
        try
        {
            _token = null;
            storage.Set(MarkKey, Connected);
            _token = await AskAsync();
            if (_token is null)
            {
                Forget();
                throw new GitHubException(GitHubFailure.SignInNeeded, Loc.T(nameof(Strings.GitHub_SignInNotKept)));
            }
        }
        catch (GitHubException ex) when (ex.Failure != GitHubFailure.SignInNeeded)
        {
            // Connected all the same; the next request asks for the token again.
        }
        finally
        {
            _lock.Release();
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc/>
    public async Task<bool> RefusedAsync(string accessToken)
    {
        await _lock.WaitAsync();
        try
        {
            if (_token is { } token && !string.Equals(token.AccessToken, accessToken, StringComparison.Ordinal))
            {
                // Another request has already got a new one.
                return true;
            }
            _token = null;
            if (!IsConnected)
            {
                return false;
            }
            // The service does not know that GitHub refuses a token. It has another one when another tab renewed it or
            // connected again; the same one means the user took back the app's access.
            if (await AskAsync() is { } current && !string.Equals(current.AccessToken, accessToken, StringComparison.Ordinal))
            {
                _token = current;
                return true;
            }
            Forget();
        }
        finally
        {
            _lock.Release();
        }
        Changed?.Invoke(this, EventArgs.Empty);
        return false;
    }

    /// <summary>
    /// Forgets the sign-in, and has the service end it at GitHub. The user is signed out whether or not the service
    /// answers; when it does not, <see cref="FinishSignOutAsync"/> tells it in a later run.
    /// </summary>
    public async Task SignOutAsync()
    {
        storage.Set(MarkKey, SigningOut);
        Changed?.Invoke(this, EventArgs.Empty);
        await FinishSignOutAsync();
    }

    /// <summary>Tells the service of a sign-out it has not heard of yet, if there is one.</summary>
    public async Task FinishSignOutAsync()
    {
        await _lock.WaitAsync();
        try
        {
            if (!string.Equals(storage.Get(MarkKey), SigningOut, StringComparison.Ordinal))
            {
                return;
            }
            _token = null;
            var (status, _) = await post(new Uri(service, "github/signout"), "{}");
            if (status == HttpStatusCode.OK && !IsConnected)
            {
                storage.Remove(MarkKey);
            }
        }
        catch (HttpRequestException)
        {
            // The mark stays, so the next run tells the service.
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>Has the service keep the sign-in as long as the user now lets it, after they changed that.</summary>
    public async Task KeepChangedAsync()
    {
        await _lock.WaitAsync();
        try
        {
            if (IsConnected && await AskAsync() is { } token)
            {
                _token = token;
            }
        }
        catch (GitHubException)
        {
            // The next request to the service says it again.
        }
        finally
        {
            _lock.Release();
        }
    }

    public void Dispose() => _lock.Dispose();

    /// <summary>The access token the service has, or <see langword="null"/> when the user has to sign in.</summary>
    /// <remarks>
    /// The caller's cancellation does not reach the service: a renewal stopped half way can lose the sign-in.
    /// </remarks>
    /// <exception cref="GitHubException">The service cannot say for now, which is not a sign-out.</exception>
    private async Task<GitHubToken?> AskAsync()
    {
        // The first refusal can come from a request that crossed another one's renewal, so it is asked once more.
        return await AskOnceAsync() ?? await AskOnceAsync();
    }

    private async Task<GitHubToken?> AskOnceAsync()
    {
        HttpStatusCode status;
        string body;
        try
        {
            (status, body) = await post(new Uri(service, "github/token"), keepsSignIn() ? """{"keep":true}""" : """{"keep":false}""");
        }
        catch (HttpRequestException ex)
        {
            throw Unavailable(ex);
        }
        if (status == HttpStatusCode.Unauthorized)
        {
            return null;
        }
        return (status == HttpStatusCode.OK ? Read(body) : null) ?? throw Unavailable();
    }

    private static GitHubToken? Read(string body)
    {
        try
        {
            using var json = JsonDocument.Parse(body);
            return GitHubHttp.String(json.RootElement, "access_token") is { Length: > 0 } token
                && json.RootElement.TryGetProperty("expires_at", out var expires) && expires.TryGetInt64(out var seconds)
                ? new GitHubToken(token, DateTimeOffset.FromUnixTimeSeconds(seconds), null, null)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private void Forget()
    {
        _token = null;
        storage.Remove(MarkKey);
    }

    private static GitHubException Unavailable(Exception? inner = null) =>
        new(GitHubFailure.Other, Loc.T(nameof(Strings.GitHub_ServiceUnavailable)), inner);

    private static Dictionary<string, string> Query(Uri address)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in address.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            values[parts[0]] = parts.Length == 2 ? Uri.UnescapeDataString(parts[1]) : string.Empty;
        }
        return values;
    }
}
