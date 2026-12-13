using PolhemMd.Credentials;

namespace PolhemMd.GoogleDrive;

/// <summary>
/// The app's connection to Google Drive: the tokens, kept in the credential store and refreshed before they run out,
/// and the one authorization in the browser that may run at a time.
/// </summary>
/// <remarks>
/// IMPORTANT: nothing here opens the browser except <see cref="AuthorizeAsync"/>, which only a user's action calls. A
/// token that stops working only changes <see cref="ConnectionAsync"/> to <see cref="DriveConnection.ReconnectNeeded"/>, so a
/// wrong judgement can never start a loop of sign-ins.
/// </remarks>
internal sealed class DriveSession(Task<ICredentialStore> store, IDriveSignIn? signIn, TimeProvider time) : IDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly Lock _authorizing = new();
    private Task<DriveAuthorization>? _authorization;
    private DrivePick _authorizationPick;
    private CancellationTokenSource? _authorizationCancel;
    private DriveToken? _token;
    private bool _loaded;

    /// <summary>Raised, on any thread, after the connection changed.</summary>
    public event EventHandler? Changed;

    /// <summary>Whether this build can connect at all: it has the client secret Google requires.</summary>
    public bool IsAvailable => signIn is not null;

    /// <summary>Whether an authorization is waiting for the user in the browser.</summary>
    public bool IsAuthorizing
    {
        get
        {
            lock (_authorizing)
            {
                return _authorization is { IsCompleted: false };
            }
        }
    }

    /// <summary>Where the connection stands, as the kept tokens tell.</summary>
    public async Task<DriveConnection> ConnectionAsync()
    {
        await _lock.WaitAsync(CancellationToken.None);
        try
        {
            await LoadAsync();
            return _token switch
            {
                null => DriveConnection.NotConnected,
                { NeedsReconnect: true } => DriveConnection.ReconnectNeeded,
                _ => DriveConnection.Connected,
            };
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>The connected account's email address, when it is known.</summary>
    public async Task<string?> AccountAsync()
    {
        await _lock.WaitAsync(CancellationToken.None);
        try
        {
            await LoadAsync();
            return _token?.Account;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>
    /// Opens Google's consent page, with the picker offering what <paramref name="pick"/> says, and keeps the tokens the user's
    /// consent gave. While one authorization runs, another call gets the same one rather than a second browser page, or,
    /// when it asks to pick something else, ends at once as cancelled. Cancelling, or running out of time, ends it
    /// without trying again.
    /// </summary>
    public Task<DriveAuthorization> AuthorizeAsync(DrivePick pick)
    {
        if (signIn is null)
        {
            return Task.FromResult(DriveAuthorization.Failed("This build of Polhem MD has no Google client secret."));
        }
        lock (_authorizing)
        {
            if (_authorization is { IsCompleted: false } running)
            {
                // The one running gives a connection to a caller that only wants one, but not what another kind of pick wants.
                return pick == DrivePick.None || pick == _authorizationPick ? running : Task.FromResult(DriveAuthorization.Cancelled);
            }
            _authorizationPick = pick;
            var cancel = new CancellationTokenSource();
            _authorizationCancel?.Dispose();
            _authorizationCancel = cancel;
            _authorization = RunAuthorizationAsync(signIn, pick, cancel);
            return _authorization;
        }
    }

    /// <summary>Stops the authorization waiting in the browser, if any; it ends as cancelled.</summary>
    public void CancelAuthorization()
    {
        lock (_authorizing)
        {
            _authorizationCancel?.Cancel();
        }
    }

    /// <summary>Keeps the account's email address, read once connected.</summary>
    public async Task SetAccountAsync(string account)
    {
        await _lock.WaitAsync(CancellationToken.None);
        try
        {
            await LoadAsync();
            if (_token is { } token && token.Account != account)
            {
                _token = token with { Account = account };
                await KeepAsync(_token);
            }
        }
        finally
        {
            _lock.Release();
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// A token to send with a request, refreshed first when it is about to run out, or when Drive just refused
    /// <paramref name="refused"/>.
    /// </summary>
    /// <exception cref="DriveException">
    /// The app is not connected, or the connection stopped working (<see cref="DriveFailure.ReconnectNeeded"/>); or Google
    /// could not be reached to refresh it.
    /// </exception>
    public async Task<string> AccessTokenAsync(CancellationToken cancellationToken, string? refused = null)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            await LoadAsync();
            if (_token is not { NeedsReconnect: false } token)
            {
                throw new DriveException(DriveFailure.ReconnectNeeded, "Not connected to Google Drive.");
            }
            var now = time.GetUtcNow();
            var rejected = refused is not null && refused == token.AccessToken;
            if (!rejected && !token.NeedsRefresh(now))
            {
                return token.AccessToken;
            }
            if (signIn is not null && token.CanRefresh(now))
            {
                try
                {
                    var response = await signIn.RefreshAsync(token.RefreshToken!, cancellationToken);
                    _token = DriveToken.FromResponse(response, time.GetUtcNow(), token);
                    await KeepAsync(_token);
                    return _token.AccessToken;
                }
                catch (DriveException ex) when (ex.Failure != DriveFailure.ReconnectNeeded)
                {
                    // Google could not be reached: the tokens stay, and the next request tries again.
                    throw;
                }
                catch (DriveException)
                {
                    // Google no longer takes the refresh token; the user reconnects below.
                }
            }
            _token = token.RanOut();
            await KeepAsync(_token);
        }
        finally
        {
            _lock.Release();
        }
        // Only a connection that stopped working gets here; every other way out of the lock returned or threw.
        Changed?.Invoke(this, EventArgs.Empty);
        throw new DriveException(DriveFailure.ReconnectNeeded, "The Google Drive connection stopped working.");
    }

    /// <summary>
    /// Forgets the tokens on this computer. Google's grant is not revoked: revoking one token revokes the app's access on
    /// every computer of the account (polhem-dev/polhem-md#157).
    /// </summary>
    public async Task DisconnectAsync()
    {
        CancelAuthorization();
        await _lock.WaitAsync(CancellationToken.None);
        try
        {
            _token = null;
            _loaded = true;
            try
            {
                var credentials = await store;
                await Task.Run(() => credentials.Remove(DriveApp.CredentialAccount), CancellationToken.None);
            }
            catch (CredentialStoreException)
            {
                // Tokens left in the store are found again in a later run; the user disconnects once more.
            }
        }
        finally
        {
            _lock.Release();
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        _lock.Dispose();
        lock (_authorizing)
        {
            _authorizationCancel?.Dispose();
            _authorizationCancel = null;
        }
    }

    private async Task<DriveAuthorization> RunAuthorizationAsync(IDriveSignIn signIn, DrivePick pick, CancellationTokenSource cancel)
    {
        // The work starts off the caller's thread, so the call returns the running task at once.
        await Task.Yield();
        if (pick != DrivePick.None && signIn is IDrivePicker picker && await UsableAccessTokenAsync() is { } accessToken)
        {
            return await picker.PickAsync(accessToken, pick, cancel.Token);
        }
        var authorization = await signIn.AuthorizeAsync(pick, cancel.Token);
        if (authorization is { Status: DriveAuthorizationStatus.Authorized, Token: { } response })
        {
            await _lock.WaitAsync(CancellationToken.None);
            try
            {
                if (cancel.IsCancellationRequested)
                {
                    // Disconnected, or stopped, while Google's answer was on its way: the tokens are not kept.
                    return DriveAuthorization.Cancelled;
                }
                await LoadAsync();
                // IMPORTANT: Google gives a new refresh token on each consent, and the earlier ones keep working
                // (polhem-dev/polhem-md#157), so the new one simply takes the old one's place. The user may have
                // chosen another account, so the account is read again once connected.
                _token = DriveToken.FromResponse(response, time.GetUtcNow());
                await KeepAsync(_token);
            }
            finally
            {
                _lock.Release();
            }
            Changed?.Invoke(this, EventArgs.Empty);
        }
        return authorization;
    }

    /// <summary>The kept access token when it is not about to run out, without refreshing it.</summary>
    private async Task<string?> UsableAccessTokenAsync()
    {
        await _lock.WaitAsync(CancellationToken.None);
        try
        {
            await LoadAsync();
            return _token is { NeedsReconnect: false } token && !token.NeedsRefresh(time.GetUtcNow()) ? token.AccessToken : null;
        }
        finally
        {
            _lock.Release();
        }
    }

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
            _token = DriveToken.Deserialize(await Task.Run(() => credentials.Get(DriveApp.CredentialAccount), CancellationToken.None));
        }
        catch (CredentialStoreException)
        {
            _token = null;
        }
    }

    private async Task KeepAsync(DriveToken token)
    {
        try
        {
            var credentials = await store;
            await Task.Run(() => credentials.Set(DriveApp.CredentialAccount, token.Serialize()), CancellationToken.None);
        }
        catch (CredentialStoreException)
        {
            // The tokens work for this run; the user reconnects after a restart.
        }
    }
}
