using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using PolhemMd.Credentials;
using PolhemMd.Localization;

namespace PolhemMd.SignIn;

/// <summary>
/// The user's sign-in to a service, such as GitHub, in the web app, which the sign-in service keeps
/// (polhem-dev/polhem-md#375). The page holds the access token in memory only, and the browser's storage has just a mark
/// that the user is connected, so the app knows it at start without asking the service.
/// <c>maintainers/auth-service.md</c> says what the service asks of the app.
/// </summary>
/// <param name="provider">What the user signs in to.</param>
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
/// is what <see cref="WebSignInProvider.MarkKey"/> has to hold once the request's turn comes, or it is not sent and answers
/// <see cref="HttpStatusCode.Conflict"/>.
/// </param>
/// <param name="keepsSignIn">Whether the user lets the sign-in outlive the browser session.</param>
/// <param name="time">The clock.</param>
internal sealed class WebSignIn(
    WebSignInProvider provider,
    ISiteStorage storage,
    Uri service,
    Uri callback,
    Func<Uri, Uri, CancellationToken, Task<Uri>> authenticate,
    Func<Uri, string, string?, Task<(HttpStatusCode Status, string Body)>> post,
    Func<bool> keepsSignIn,
    TimeProvider time) : IDisposable
{
    /// <summary>Connected. The ID after it tells a tab that another one has connected again since.</summary>
    internal const string ConnectedPrefix = "connected:";

    /// <summary>The provider was opened in a popup, and this page has not heard yet how that ended.</summary>
    internal const string Connecting = "connecting";

    /// <summary>The user signed out, but the service has not been told yet.</summary>
    internal const string SigningOut = "signing-out";

    /// <summary>As <see cref="Connecting"/>, while the service still had to be told of a sign-out.</summary>
    internal const string Replacing = "replacing";

    /// <summary>How long the service is left alone after it could not answer.</summary>
    private static readonly TimeSpan s_retryDelay = TimeSpan.FromSeconds(10);

    private readonly SemaphoreSlim _lock = new(1, 1);
    private WebToken? _token;
    private string? _tokenMark;
    private DateTimeOffset _retryAt;
    private bool _endingSignIn;

    /// <summary>Raised after the user connected or disconnected, or the sign-in ran out.</summary>
    public event EventHandler? Changed;

    /// <summary>Whether the user is connected, as far as the app knows without asking.</summary>
    // Read each time, because another tab may have connected or disconnected since.
    public bool IsConnected => Mark?.StartsWith(ConnectedPrefix, StringComparison.Ordinal) == true;

    /// <summary>
    /// What the browser's storage says: <see cref="ConnectedPrefix"/> and an ID of the sign-in, <see cref="Connecting"/>,
    /// <see cref="SigningOut"/>, <see cref="Replacing"/>, or nothing.
    /// </summary>
    public string? Mark => storage.Get(provider.MarkKey);

    /// <summary>A token to send with a request, renewed first when it is about to run out.</summary>
    /// <exception cref="WebSignInException">
    /// The user is not connected, or the sign-in ran out (<see cref="WebSignInException.SignInNeeded"/>), or the service
    /// cannot renew the token for now, which leaves the user connected.
    /// </exception>
    public async Task<string> AccessTokenAsync(CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (!FollowMark())
            {
                throw new WebSignInException(signInNeeded: true, $"Not connected to {provider.Name}.");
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
            catch (WebSignInException) when (_token is { } kept && time.GetUtcNow() < kept.ExpiresAt)
            {
                return _token.AccessToken;
            }
            Forget();
        }
        finally
        {
            _lock.Release();
        }
        RaiseChanged();
        throw new WebSignInException(signInNeeded: true, $"The {provider.Name} sign-in ran out.");
    }

    /// <summary>
    /// Connects the user in a popup, which the browser allows only from a click. With <paramref name="pick"/>, the popup
    /// also asks what to pick, and opens for a user who is connected too, who signs in again with it.
    /// </summary>
    /// <param name="pick">What the service has the user pick, or <see langword="null"/> to only connect.</param>
    /// <param name="finishing">Called once the popup is done and connecting can no longer be stopped.</param>
    /// <param name="cancellationToken">Closes the popup.</param>
    /// <returns>The IDs picked.</returns>
    /// <exception cref="WebSignInException">Connecting failed.</exception>
    /// <exception cref="OperationCanceledException">Connecting was cancelled, declined, or the user closed the popup.</exception>
    public async Task<IReadOnlyList<string>> ConnectAsync(string? pick, Action? finishing, CancellationToken cancellationToken)
    {
        // WARNING: nothing may be awaited before the popup opens, or the browser no longer takes it for the user's click.
        if (_endingSignIn)
        {
            // Its answer drops the service's cookie, which would then be the new sign-in's.
            throw new WebSignInException(signInNeeded: false, Loc.F(nameof(Strings.SignIn_StillDisconnecting), provider.Name));
        }
        IReadOnlyList<string> picked = [];
        if (!IsConnected || pick is not null)
        {
            picked = await OpenPopupAsync(pick, cancellationToken);
            finishing?.Invoke();
            await StartUsingAsync();
        }
        // Otherwise another tab has connected since.
        RaiseChanged();
        return picked;
    }

    /// <summary>Raises <see cref="Changed"/> for what a user of this class keeps next to the sign-in.</summary>
    public void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);

    private async Task<IReadOnlyList<string>> OpenPopupAsync(string? pick, CancellationToken cancellationToken)
    {
        // A user who is connected stays so, with the mark there is, until the popup has ended.
        var wasConnected = IsConnected;
        // The mark is left when the popup does not report back, as when this page is reloaded meanwhile: the service may
        // have the sign-in all the same, which `StartAsync` finds out in the next run.
        var replaces = Mark is SigningOut or Replacing;
        if (!wasConnected)
        {
            storage.Set(provider.MarkKey, replaces ? Replacing : Connecting);
        }
        var answered = false;
        var finished = false;
        try
        {
            var state = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            var answer = await authenticate(new Uri(service, $"{provider.Id}/start?state={state}&keep={(keepsSignIn() ? 1 : 0)}{(pick is null ? "" : "&pick=" + pick)}"), callback, cancellationToken);
            var query = Query(answer);
            if (!string.Equals(query.GetValueOrDefault("state"), state, StringComparison.Ordinal))
            {
                throw new WebSignInException(signInNeeded: false, "The answer does not belong to this sign-in.");
            }
            answered = true;
            switch (query.GetValueOrDefault("error"))
            {
                case null:
                    finished = true;
                    return (query.GetValueOrDefault("picked_file_ids") ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries);
                case "access_denied":
                    throw new OperationCanceledException($"The user declined on {provider.Name}'s page.");
                default:
                    throw new WebSignInException(signInNeeded: false, Loc.T(nameof(Strings.SignIn_ServiceUnavailable)));
            }
        }
        finally
        {
            // A user who cancelled gets no sign-in, even if the service had it by then.
            if (!finished && !wasConnected && (Mark is Replacing
                || (cancellationToken.IsCancellationRequested && Mark is Connecting)))
            {
                storage.Set(provider.MarkKey, SigningOut);
            }
            if (wasConnected && (finished || !answered) && IsConnected)
            {
                // The service may have another sign-in now, also when the popup was closed before it reported back, so no
                // tab goes on with the token of the earlier one. An error the service reports leaves the sign-in as it was.
                storage.Set(provider.MarkKey, NewMark());
            }
        }
    }

    /// <summary>Marks the sign-in the service has just got as this browser's, and gets its token.</summary>
    /// <exception cref="WebSignInException">The browser did not keep the service's cookie.</exception>
    private async Task StartUsingAsync()
    {
        await _lock.WaitAsync();
        try
        {
            if (Mark is SigningOut)
            {
                throw new OperationCanceledException("The user signed out meanwhile.");
            }
            MarkConnected();
            _token = await AskAsync();
            if (_token is null)
            {
                Forget();
                throw new WebSignInException(signInNeeded: true, Loc.T(nameof(Strings.SignIn_NotKept)));
            }
        }
        catch (WebSignInException ex) when (!ex.SignInNeeded)
        {
            // Connected all the same; the next request asks for the token again.
            _retryAt = default;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>
    /// Takes note that the provider refused a token this sign-in gave. Returns whether another one is ready to try; without
    /// one, the sign-in is over.
    /// </summary>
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
            // The service does not know that the provider refuses a token. It has another one when another tab renewed it or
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
        RaiseChanged();
        return false;
    }

    /// <summary>
    /// Forgets the sign-in, and has the service end it. The user is signed out whether or not the service
    /// answers; when it does not, <see cref="StartAsync"/> tells it in a later run.
    /// </summary>
    public Task SignOutAsync()
    {
        storage.Set(provider.MarkKey, SigningOut);
        storage.Remove(provider.KeepPendingKey);
        var ending = EndSignInAsync();
        RaiseChanged();
        return ending;
    }

    /// <summary>Finishes with the service what an earlier run of the app did not get to finish; asks it nothing otherwise.</summary>
    /// <returns>Whether it found the user signed in by a popup that ended without this page.</returns>
    public async Task<bool> StartAsync()
    {
        if (storage.Get(provider.KeepPendingKey) is not null)
        {
            storage.Remove(provider.KeepPendingKey);
            if (IsConnected && !keepsSignIn())
            {
                // The service still has a sign-in that outlives the browser session, which may have been another person's.
                storage.Set(provider.MarkKey, SigningOut);
            }
        }
        switch (Mark)
        {
            case Connecting:
                return await AdoptAsync();
            case Replacing:
                storage.Set(provider.MarkKey, SigningOut);
                await EndSignInAsync();
                break;
            case SigningOut:
                await EndSignInAsync();
                break;
        }
        return false;
    }

    /// <summary>Uses the sign-in of a popup that ended without this page, if the service got one.</summary>
    private async Task<bool> AdoptAsync()
    {
        await _lock.WaitAsync();
        try
        {
            var token = await AskAsync();
            if (!string.Equals(Mark, Connecting, StringComparison.Ordinal))
            {
                return false;
            }
            if (token is null)
            {
                storage.Remove(provider.MarkKey);
                return false;
            }
            MarkConnected();
            _token = token;
        }
        catch (WebSignInException)
        {
            // The mark stays, so the next run asks again.
            return false;
        }
        finally
        {
            _lock.Release();
        }
        RaiseChanged();
        return true;
    }

    /// <summary>Tells the service of the sign-out the mark says it has not heard of.</summary>
    private async Task EndSignInAsync()
    {
        _endingSignIn = true;
        await _lock.WaitAsync();
        try
        {
            _token = null;
            var (status, _) = await post(new Uri(service, $"{provider.Id}/signout"), "{}", SigningOut);
            if (status == HttpStatusCode.OK && string.Equals(Mark, SigningOut, StringComparison.Ordinal))
            {
                storage.Remove(provider.MarkKey);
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
            storage.Remove(provider.KeepPendingKey);
        }
        else
        {
            storage.Set(provider.KeepPendingKey, "true");
        }
        await _lock.WaitAsync();
        try
        {
            if (FollowMark() && await AskAsync() is { } token)
            {
                _token = token;
            }
        }
        catch (WebSignInException)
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
    /// <exception cref="WebSignInException">The service cannot say for now, which is not a sign-out.</exception>
    private async Task<WebToken?> AskAsync()
    {
        // The first refusal can come from a request that crossed another one's renewal, so it is asked once more.
        return await AskOnceAsync() ?? await AskOnceAsync();
    }

    private async Task<WebToken?> AskOnceAsync()
    {
        var keeps = keepsSignIn();
        HttpStatusCode status;
        string body;
        try
        {
            (status, body) = await post(new Uri(service, $"{provider.Id}/token"), keeps ? """{"keep":true}""" : """{"keep":false}""", null);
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
                storage.Remove(provider.KeepPendingKey);
            }
            return token;
        }
        _retryAt = time.GetUtcNow() + s_retryDelay;
        throw Unavailable();
    }

    private static WebToken? Read(string body)
    {
        try
        {
            using var json = JsonDocument.Parse(body);
            return json.RootElement.ValueKind == JsonValueKind.Object
                && json.RootElement.TryGetProperty("access_token", out var access) && access.ValueKind == JsonValueKind.String
                && access.GetString() is { Length: > 0 } token
                && json.RootElement.TryGetProperty("expires_at", out var expires) && expires.TryGetInt64(out var seconds)
                ? new WebToken(token, DateTimeOffset.FromUnixTimeSeconds(seconds))
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string NewMark() => ConnectedPrefix + Convert.ToHexString(RandomNumberGenerator.GetBytes(8));

    private void MarkConnected()
    {
        storage.Set(provider.MarkKey, NewMark());
        FollowMark();
    }

    /// <summary>
    /// Whether the user is connected. A token of an earlier sign-in, which another tab has ended or replaced since, is dropped.
    /// </summary>
    private bool FollowMark()
    {
        var mark = Mark;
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
        if (string.Equals(Mark, _tokenMark, StringComparison.Ordinal))
        {
            storage.Remove(provider.MarkKey);
        }
    }

    private WebSignInException Unavailable(Exception? inner = null) =>
        new(signInNeeded: false, Loc.F(nameof(Strings.SignIn_ServiceDown), provider.Name), inner);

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
