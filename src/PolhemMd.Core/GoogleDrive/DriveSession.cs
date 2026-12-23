using PolhemMd.Credentials;

namespace PolhemMd.GoogleDrive;

/// <summary>
/// The connection to Google Drive of an app that keeps the tokens itself, in the credential store, and refreshes them
/// before they run out.
/// </summary>
internal sealed class DriveSession(Task<ICredentialStore> store, IDriveSignIn? signIn, TimeProvider time) : IDriveSession, IDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly DriveAuthorizationRun _run = new();
    private DriveToken? _token;
    private bool _loaded;

    /// <inheritdoc/>
    public event EventHandler? Changed;

    /// <inheritdoc/>
    /// <remarks>A desktop build needs the client secret Google requires.</remarks>
    public bool IsAvailable => signIn is not null;

    /// <inheritdoc/>
    public bool IsAuthorizing => _run.IsRunning;

    /// <inheritdoc/>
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

    /// <inheritdoc/>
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

    /// <inheritdoc/>
    public bool LacksAccount => false;

    /// <inheritdoc/>
    public Task<DriveAuthorization> AuthorizeAsync(DrivePick pick) =>
        signIn is null
            ? Task.FromResult(DriveAuthorization.Failed("This build of Polhem MD has no Google client secret."))
            : _run.Start(pick, cancellationToken => RunAuthorizationAsync(signIn, pick, cancellationToken));

    /// <inheritdoc/>
    public void CancelAuthorization() => _run.Cancel();

    /// <inheritdoc/>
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

    /// <inheritdoc/>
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

    /// <inheritdoc/>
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
        _run.Dispose();
    }

    private async Task<DriveAuthorization> RunAuthorizationAsync(IDriveSignIn signIn, DrivePick pick, CancellationToken cancellationToken)
    {
        // The work starts off the caller's thread, so the call returns the running task at once.
        await Task.Yield();
        var authorization = await signIn.AuthorizeAsync(pick, cancellationToken);
        if (authorization is { Status: DriveAuthorizationStatus.Authorized, Token: { } response })
        {
            await _lock.WaitAsync(CancellationToken.None);
            try
            {
                if (cancellationToken.IsCancellationRequested)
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
