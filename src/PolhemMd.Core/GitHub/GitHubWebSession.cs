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
/// the body; throws <see cref="HttpRequestException"/> when the service cannot be reached. Its last argument, when given,
/// is what <see cref="MarkKey"/> has to hold once the request's turn comes, or it is not sent and answers
/// <see cref="HttpStatusCode.Conflict"/>.
/// </param>
/// <param name="keepsSignIn">Whether the user lets the sign-in outlive the browser session.</param>
/// <param name="time">The clock.</param>
internal sealed class GitHubWebSession(
    ISiteStorage storage,
    Uri service,
    Uri callback,
    Func<Uri, Uri, CancellationToken, Task<Uri>> authenticate,
    Func<Uri, string, string?, Task<(HttpStatusCode Status, string Body)>> post,
    Func<bool> keepsSignIn,
    TimeProvider time) : IGitHubSession, IDisposable
{
    /// <summary>
    /// Where the mark is kept: <see cref="ConnectedPrefix"/> and an ID of the sign-in, <see cref="Connecting"/>,
    /// <see cref="SigningOut"/>, <see cref="Replacing"/>, or nothing.
    /// </summary>
    internal const string MarkKey = "polhem-md.github";

    /// <summary>Connected. The ID after it tells a tab that another one has connected again since.</summary>
    internal const string ConnectedPrefix = "connected:";

    /// <summary>GitHub was opened in a popup, and this page has not heard yet how that ended.</summary>
    internal const string Connecting = "connecting";

    /// <summary>The user signed out, but the service has not been told yet.</summary>
    internal const string SigningOut = "signing-out";

    /// <summary>As <see cref="Connecting"/>, while the service still had to be told of a sign-out.</summary>
    internal const string Replacing = "replacing";

    /// <summary>
    /// Set while the service has not been told that the sign-in may no longer outlive the browser session.
    /// </summary>
    internal const string KeepPendingKey = "polhem-md.github-keep-pending";

    /// <summary>How long the service is left alone after it could not answer.</summary>
    private static readonly TimeSpan s_retryDelay = TimeSpan.FromSeconds(10);

    private readonly SemaphoreSlim _lock = new(1, 1);
    private GitHubToken? _token;
    private string? _tokenMark;
    private DateTimeOffset _retryAt;
    private bool _endingSignIn;

    /// <inheritdoc/>
    public event EventHandler? Changed;

    /// <inheritdoc/>
    public bool ConnectsWithCode => false;

    // Read each time, because another tab may have connected or disconnected since.
    private bool IsConnected => storage.Get(MarkKey)?.StartsWith(ConnectedPrefix, StringComparison.Ordinal) == true;

    /// <inheritdoc/>
    public Task<bool> IsSignedInAsync() => Task.FromResult(IsConnected);

    /// <inheritdoc/>
    public async Task<string> AccessTokenAsync(CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (!FollowMark())
            {
                throw new GitHubException(GitHubFailure.SignInNeeded, "Not signed in to GitHub.");
            }
            var now = time.GetUtcNow();
            // A clock set back since must not make the wait longer.
            var waits = now < _retryAt && _retryAt - now <= s_retryDelay;
            if (_token is { } token && (!token.NeedsRefresh(now) || (waits && now < token.ExpiresAt)))
            {
                return token.AccessToken;
            }
            if (waits)
            {
                throw Unavailable();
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
    public async Task ConnectAsync(Action<GitHubDeviceCode?> progress, CancellationToken cancellationToken)
    {
        // WARNING: nothing may be awaited before the popup opens, or the browser no longer takes it for the user's click.
        if (_endingSignIn)
        {
            // Its answer drops the service's cookie, which would then be the new sign-in's.
            throw new GitHubException(GitHubFailure.Other, Loc.T(nameof(Strings.GitHub_StillDisconnecting)));
        }
        if (!IsConnected)
        {
            await OpenPopupAsync(cancellationToken);
            progress(null);
            await StartUsingAsync();
        }
        // Otherwise another tab has connected since.
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private async Task OpenPopupAsync(CancellationToken cancellationToken)
    {
        // The mark is left when the popup does not report back, as when this page is reloaded meanwhile: the service may
        // have the sign-in all the same, which `StartAsync` finds out in the next run.
        var replaces = storage.Get(MarkKey) is SigningOut or Replacing;
        storage.Set(MarkKey, replaces ? Replacing : Connecting);
        var finished = false;
        try
        {
            var state = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            var answer = await authenticate(new Uri(service, $"github/start?state={state}&keep={(keepsSignIn() ? 1 : 0)}"), callback, cancellationToken);
            var query = Query(answer);
            if (!string.Equals(query.GetValueOrDefault("state"), state, StringComparison.Ordinal))
            {
                throw new GitHubException(GitHubFailure.Other, "The answer does not belong to this sign-in.");
            }
            switch (query.GetValueOrDefault("error"))
            {
                case null:
                    finished = true;
                    break;
                case "access_denied":
                    throw new OperationCanceledException("The user declined on GitHub.");
                default:
                    throw new GitHubException(GitHubFailure.Other, Loc.T(nameof(Strings.GitHub_ServiceUnavailable)));
            }
        }
        finally
        {
            // A user who cancelled gets no sign-in, even if the service had it by then.
            if (!finished && (storage.Get(MarkKey) is Replacing
                || (cancellationToken.IsCancellationRequested && storage.Get(MarkKey) is Connecting)))
            {
                storage.Set(MarkKey, SigningOut);
            }
        }
    }

    /// <summary>Marks the sign-in the service has just got as this browser's, and gets its token.</summary>
    /// <exception cref="GitHubException">The browser did not keep the service's cookie.</exception>
    private async Task StartUsingAsync()
    {
        await _lock.WaitAsync();
        try
        {
            MarkConnected();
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
            _retryAt = default;
        }
        finally
        {
            _lock.Release();
        }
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
            if (!FollowMark())
            {
                return false;
            }
            _token = null;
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
    /// answers; when it does not, <see cref="StartAsync"/> tells it in a later run.
    /// </summary>
    public Task SignOutAsync()
    {
        storage.Set(MarkKey, SigningOut);
        storage.Remove(KeepPendingKey);
        var ending = EndSignInAsync();
        Changed?.Invoke(this, EventArgs.Empty);
        return ending;
    }

    /// <summary>Finishes with the service what an earlier run of the app did not get to finish; asks it nothing otherwise.</summary>
    public async Task StartAsync()
    {
        if (storage.Get(KeepPendingKey) is not null)
        {
            storage.Remove(KeepPendingKey);
            if (IsConnected && !keepsSignIn())
            {
                // The service still has a sign-in that outlives the browser session, which may have been another person's.
                storage.Set(MarkKey, SigningOut);
            }
        }
        switch (storage.Get(MarkKey))
        {
            case Connecting:
                await AdoptAsync();
                break;
            case Replacing:
                storage.Set(MarkKey, SigningOut);
                await EndSignInAsync();
                break;
            case SigningOut:
                await EndSignInAsync();
                break;
        }
    }

    /// <summary>Uses the sign-in of a popup that ended without this page, if the service got one.</summary>
    private async Task AdoptAsync()
    {
        await _lock.WaitAsync();
        try
        {
            var token = await AskAsync();
            if (!string.Equals(storage.Get(MarkKey), Connecting, StringComparison.Ordinal))
            {
                return;
            }
            if (token is null)
            {
                storage.Remove(MarkKey);
                return;
            }
            MarkConnected();
            _token = token;
        }
        catch (GitHubException)
        {
            // The mark stays, so the next run asks again.
            return;
        }
        finally
        {
            _lock.Release();
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Tells the service of the sign-out the mark says it has not heard of.</summary>
    private async Task EndSignInAsync()
    {
        _endingSignIn = true;
        await _lock.WaitAsync();
        try
        {
            _token = null;
            var (status, _) = await post(new Uri(service, "github/signout"), "{}", SigningOut);
            if (status == HttpStatusCode.OK && string.Equals(storage.Get(MarkKey), SigningOut, StringComparison.Ordinal))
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
            _endingSignIn = false;
            _lock.Release();
        }
    }

    /// <summary>Has the service keep the sign-in as long as the user now lets it, after they changed that.</summary>
    public async Task KeepChangedAsync()
    {
        if (!IsConnected)
        {
            return;
        }
        if (keepsSignIn())
        {
            storage.Remove(KeepPendingKey);
        }
        else
        {
            storage.Set(KeepPendingKey, "true");
        }
        await _lock.WaitAsync();
        try
        {
            if (FollowMark() && await AskAsync() is { } token)
            {
                _token = token;
            }
        }
        catch (GitHubException)
        {
            // The next request to the service says it again, or `StartAsync` signs out.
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
        var keeps = keepsSignIn();
        HttpStatusCode status;
        string body;
        try
        {
            (status, body) = await post(new Uri(service, "github/token"), keeps ? """{"keep":true}""" : """{"keep":false}""", null);
        }
        catch (HttpRequestException ex)
        {
            _retryAt = time.GetUtcNow() + s_retryDelay;
            throw Unavailable(ex);
        }
        if (status == HttpStatusCode.Unauthorized)
        {
            return null;
        }
        if (status == HttpStatusCode.OK && Read(body) is { } token)
        {
            _retryAt = default;
            if (!keeps)
            {
                storage.Remove(KeepPendingKey);
            }
            return token;
        }
        _retryAt = time.GetUtcNow() + s_retryDelay;
        throw Unavailable();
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

    private void MarkConnected()
    {
        storage.Set(MarkKey, ConnectedPrefix + Convert.ToHexString(RandomNumberGenerator.GetBytes(8)));
        FollowMark();
    }

    /// <summary>
    /// Whether GitHub is connected. A token of an earlier sign-in, which another tab has ended or replaced since, is dropped.
    /// </summary>
    private bool FollowMark()
    {
        var mark = storage.Get(MarkKey);
        if (!string.Equals(mark, _tokenMark, StringComparison.Ordinal))
        {
            _token = null;
            _tokenMark = mark;
            _retryAt = default;
        }
        return IsConnected;
    }

    private void Forget()
    {
        _token = null;
        if (string.Equals(storage.Get(MarkKey), _tokenMark, StringComparison.Ordinal))
        {
            storage.Remove(MarkKey);
        }
    }

    private static GitHubException Unavailable(Exception? inner = null) =>
        new(GitHubFailure.Other, Loc.T(nameof(Strings.GitHub_ServiceDown)), inner);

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
