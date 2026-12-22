using PolhemMd.Credentials;

namespace PolhemMd.GitHub;

/// <summary>
/// The user's sign-in to GitHub with the device flow: the token, kept in the credential store, and refreshed before it
/// runs out.
/// </summary>
internal sealed class GitHubSession(Task<ICredentialStore> store, GitHubSignIn signIn, TimeProvider time) : IGitHubSession, IDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private GitHubToken? _token;
    private bool _loaded;

    /// <inheritdoc/>
    public event EventHandler? Changed;

    /// <inheritdoc/>
    public bool ConnectsWithCode => true;

    /// <summary>Whether the user is signed in, as far as the kept token tells.</summary>
    public async Task<bool> IsSignedInAsync()
    {
        await _lock.WaitAsync();
        try
        {
            await LoadAsync();
            return _token is not null;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>
    /// A token to send with a request, refreshed first when it is about to run out.
    /// </summary>
    /// <exception cref="GitHubException">The user is not signed in, or the sign-in ran out; they sign in again.</exception>
    public async Task<string> AccessTokenAsync(CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            await LoadAsync();
            if (_token is not { } token)
            {
                throw new GitHubException(GitHubFailure.SignInNeeded, "Not signed in to GitHub.");
            }
            var now = time.GetUtcNow();
            if (!token.NeedsRefresh(now))
            {
                return token.AccessToken;
            }
            if (token.CanRefresh(now))
            {
                try
                {
                    // IMPORTANT: the caller's cancellation does not reach the refresh. Once GitHub has the request it may
                    // have taken back the old refresh token, so stopping before the new one is kept would sign the user
                    // out. The refresh ends on its own within `GitHubHttp.Timeout`, and the lock keeps a second caller from
                    // refreshing with the old token meanwhile. An answer lost to that timeout or to a dropped connection
                    // still loses the new token; nothing on this side can recover it.
                    var refreshed = await signIn.RefreshAsync(token.RefreshToken!, CancellationToken.None);
                    // IMPORTANT: GitHub takes the old refresh token back as soon as it gives a new one, so the new one is
                    // kept before it is used. If the store refuses, the token still works for this run.
                    _token = refreshed;
                    await KeepAsync(refreshed);
                    return refreshed.AccessToken;
                }
                catch (GitHubException ex) when (ex.Failure == GitHubFailure.SignInNeeded)
                {
                    // The refresh token ran out or was revoked; the user signs in again below.
                }
            }
            await ForgetAsync();
        }
        finally
        {
            _lock.Release();
        }
        // Only a sign-in that ran out gets here; every other way out of the lock returned or threw.
        Changed?.Invoke(this, EventArgs.Empty);
        throw new GitHubException(GitHubFailure.SignInNeeded, "The GitHub sign-in ran out.");
    }

    /// <inheritdoc/>
    public async Task ConnectAsync(Action<GitHubDeviceCode?> progress, CancellationToken cancellationToken)
    {
        var device = await signIn.StartAsync(cancellationToken);
        progress(device);
        await SignedInAsync(await signIn.WaitAsync(device, cancellationToken));
    }

    /// <inheritdoc/>
    public async Task<bool> RefusedAsync(string accessToken)
    {
        // The token was revoked, or the user uninstalled the app; the user signs in again.
        await SignOutAsync();
        return false;
    }

    /// <summary>Keeps the token of a finished sign-in.</summary>
    public async Task SignedInAsync(GitHubToken token)
    {
        await _lock.WaitAsync();
        try
        {
            _token = token;
            _loaded = true;
            await KeepAsync(token);
        }
        finally
        {
            _lock.Release();
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Forgets the token, after the user signed out or GitHub stopped taking it.</summary>
    public async Task SignOutAsync()
    {
        await _lock.WaitAsync();
        try
        {
            await ForgetAsync();
        }
        finally
        {
            _lock.Release();
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose() => _lock.Dispose();

    private async Task LoadAsync()
    {
        if (_loaded)
        {
            return;
        }
        _loaded = true;
        try
        {
            var credentials = await store;
            // WARNING: reading the macOS Keychain can wait for the user to allow it in a system dialog, so it is never
            // done on the UI thread.
            _token = GitHubToken.Deserialize(await Task.Run(() => credentials.Get(GitHubApp.CredentialAccount)));
        }
        catch (CredentialStoreException)
        {
            _token = null;
        }
    }

    private async Task KeepAsync(GitHubToken token)
    {
        try
        {
            var credentials = await store;
            await Task.Run(() => credentials.Set(GitHubApp.CredentialAccount, token.Serialize()));
        }
        catch (CredentialStoreException)
        {
            // The token works for this run; the user signs in again after a restart.
        }
    }

    private async Task ForgetAsync()
    {
        _token = null;
        _loaded = true;
        try
        {
            var credentials = await store;
            await Task.Run(() => credentials.Remove(GitHubApp.CredentialAccount));
        }
        catch (CredentialStoreException)
        {
            // A token left in the store is refused by GitHub once it runs out, which signs the user out again.
        }
    }
}
