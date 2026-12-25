using PolhemMd.Credentials;
using PolhemMd.Localization;
using PolhemMd.SignIn;

namespace PolhemMd.GoogleDrive;

/// <summary>
/// The connection to Google Drive of the web app, which <see cref="WebSignIn"/> keeps with the sign-in service
/// (polhem-dev/polhem-md#387), and Google Picker on the app's own page (polhem-dev/polhem-md#242).
/// </summary>
/// <param name="signIn">The sign-in to Google.</param>
/// <param name="storage">Where the account is kept, which every tab of the browser shares.</param>
/// <param name="keepsSignIn">Whether the user lets the sign-in outlive the browser session.</param>
/// <param name="credentials">Where versions up to 0.10.0 kept an access token, which is removed.</param>
/// <param name="showPicker">
/// Shows Google Picker with the access token, offering what the pick says, and returns the IDs picked, or
/// <see langword="null"/> when the user picked nothing.
/// </param>
/// <param name="picksInPopup">
/// Whether the picker has to show in the popup of the sign-in instead, after Google's consent page, because the browser
/// keeps Google's cookies from a picker on the app's page (polhem-dev/polhem-md#400).
/// </param>
internal sealed class DriveWebSession(
    WebSignIn signIn,
    ISiteStorage storage,
    Func<bool> keepsSignIn,
    Task<ICredentialStore> credentials,
    Func<string, DrivePick, CancellationToken, Task<IReadOnlyList<string>?>> showPicker,
    bool picksInPopup) : IDriveSession, IDisposable
{
    /// <summary>
    /// Holds the account's email address from connecting until the user disconnects, or an empty text while it is not
    /// known or not to be kept. It being there without a sign-in means that the connection stopped working.
    /// </summary>
    internal const string AccountKey = "polhem-md.google-drive-account";

    private readonly DriveAuthorizationRun _run = new();
    private Task? _movingEarlierToken;

    // The address, and the sign-in it belongs to, for when it is not to be kept in the storage.
    private (string? Mark, string Account)? _account;

    /// <inheritdoc/>
    public event EventHandler? Changed
    {
        add => signIn.Changed += value;
        remove => signIn.Changed -= value;
    }

    /// <inheritdoc/>
    public bool IsAvailable => true;

    /// <inheritdoc/>
    public bool IsAuthorizing => _run.IsRunning;

    /// <inheritdoc/>
    public async Task<DriveConnection> ConnectionAsync()
    {
        await MoveEarlierTokenAsync();
        return signIn.IsConnected ? DriveConnection.Connected
            : storage.Get(AccountKey) is null ? DriveConnection.NotConnected
            : DriveConnection.ReconnectNeeded;
    }

    /// <inheritdoc/>
    public async Task<string?> AccountAsync()
    {
        await MoveEarlierTokenAsync();
        return KnownAccount;
    }

    /// <inheritdoc/>
    public bool LacksAccount => signIn.IsConnected && KnownAccount is null;

    private string? KnownAccount => storage.Get(AccountKey) switch
    {
        null => null,
        "" => _account is { } known && known.Mark == signIn.Mark ? known.Account : null,
        var account => account,
    };

    /// <inheritdoc/>
    // WARNING: nothing may be awaited before the popup opens, or the browser no longer takes it for the user's click.
    public Task<DriveAuthorization> AuthorizeAsync(DrivePick pick) => _run.Start(pick, cancellationToken => ConnectAndPickAsync(pick, cancellationToken));

    /// <inheritdoc/>
    public void CancelAuthorization() => _run.Cancel();

    /// <inheritdoc/>
    public Task SetAccountAsync(string account)
    {
        if (signIn.IsConnected)
        {
            _account = (signIn.Mark, account);
            storage.Set(AccountKey, keepsSignIn() ? account : string.Empty);
            signIn.RaiseChanged();
        }
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task<string> AccessTokenAsync(CancellationToken cancellationToken, string? refused = null)
    {
        try
        {
            if (refused is not null && !await signIn.RefusedAsync(refused))
            {
                throw new DriveException(DriveFailure.ReconnectNeeded, "The Google Drive connection stopped working.");
            }
            return await signIn.AccessTokenAsync(cancellationToken);
        }
        catch (WebSignInException ex)
        {
            throw new DriveException(ex.SignInNeeded ? DriveFailure.ReconnectNeeded : DriveFailure.Other, ex.Message, ex);
        }
    }

    /// <inheritdoc/>
    public Task DisconnectAsync()
    {
        CancelAuthorization();
        _account = null;
        storage.Remove(AccountKey);
        return signIn.SignOutAsync();
    }

    /// <summary>Finishes with the service what an earlier run of the app did not get to finish.</summary>
    public async Task StartAsync()
    {
        await MoveEarlierTokenAsync();
        if (await signIn.StartAsync())
        {
            // The sign-in of a popup that ended without the page: which account it is was not read.
            storage.Set(AccountKey, string.Empty);
        }
    }

    /// <summary>Keeps the connection as long as the user now lets it, after they changed that.</summary>
    public async Task KeepChangedAsync()
    {
        if (await AccountAsync() is { } account)
        {
            _account = (signIn.Mark, account);
            storage.Set(AccountKey, keepsSignIn() ? account : string.Empty);
        }
        await signIn.KeepChangedAsync();
    }

    public void Dispose()
    {
        _run.Dispose();
        signIn.Dispose();
    }

    private async Task<DriveAuthorization> ConnectAndPickAsync(DrivePick pick, CancellationToken cancellationToken)
    {
        var wasConnected = signIn.IsConnected;
        try
        {
            if (picksInPopup && pick != DrivePick.None)
            {
                return Picked(await ConnectAsync(pick, cancellationToken));
            }
            if (!wasConnected)
            {
                await ConnectAsync(DrivePick.None, cancellationToken);
            }
            return pick == DrivePick.None
                ? new DriveAuthorization(DriveAuthorizationStatus.Authorized, null, [], null)
                : await PickAsync(await signIn.AccessTokenAsync(cancellationToken), pick, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return DriveAuthorization.Cancelled;
        }
        catch (WebSignInException ex)
        {
            // By now the browser may no longer take a popup for the user's click, so the user tries again.
            return DriveAuthorization.Failed(wasConnected && ex.SignInNeeded ? Loc.T(nameof(Strings.Drive_RanOut)) : ex.Message);
        }
    }

    private async Task<IReadOnlyList<string>> ConnectAsync(DrivePick pick, CancellationToken cancellationToken)
    {
        var wasConnected = signIn.IsConnected;
        var mark = signIn.Mark;
        var account = storage.Get(AccountKey);
        if (wasConnected && pick != DrivePick.None)
        {
            // The user may choose another account in the popup, and this page may be reloaded before it hears of that. Then
            // no address shows, rather than the wrong one. This page goes on showing it while the sign-in is the same.
            _account = KnownAccount is { } known ? (mark, known) : null;
            storage.Set(AccountKey, string.Empty);
        }
        var signedIn = false;
        var connecting = signIn.ConnectAsync(
            pick == DrivePick.None ? null : pick.ToName(),
            () =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                signedIn = true;
            },
            cancellationToken);
        IReadOnlyList<string> picked;
        try
        {
            picked = await connecting.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Stopped, or disconnected. The service's answer, which may take long, is not waited for.
            if (signedIn && !wasConnected)
            {
                _ = signIn.SignOutAsync();
            }
            // Still connected otherwise, but perhaps with another account, so it is read again.
            _account = null;
            throw;
        }
        catch when (wasConnected && signIn.Mark == mark)
        {
            // Google or the service said no, which leaves the sign-in there was.
            storage.Set(AccountKey, account ?? string.Empty);
            throw;
        }
        if (!signIn.IsConnected)
        {
            throw new OperationCanceledException("Another tab disconnected meanwhile.");
        }
        if (signedIn)
        {
            // The user may have chosen another account, so it is read again.
            storage.Set(AccountKey, string.Empty);
            signIn.RaiseChanged();
        }
        return picked;
    }

    private async Task<DriveAuthorization> PickAsync(string accessToken, DrivePick pick, CancellationToken cancellationToken)
    {
        IReadOnlyList<string>? picked;
        try
        {
            picked = await showPicker(accessToken, pick, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Boundary: Google Picker is a script Google serves, and how it fails to load is not listed.
            return DriveAuthorization.Failed(ex.Message);
        }
        return Picked(picked);
    }

    // Picking nothing ends as cancelled, as closing the picker in the authorization of the other apps does.
    private static DriveAuthorization Picked(IReadOnlyList<string>? picked) => picked is { Count: > 0 }
        ? new DriveAuthorization(DriveAuthorizationStatus.Authorized, null, picked, null)
        : DriveAuthorization.Cancelled;

    /// <summary>
    /// Removes the access token an earlier version kept in the browser's storage, once per run. The account stays, shown as
    /// one to reconnect.
    /// </summary>
    private Task MoveEarlierTokenAsync()
    {
        return _movingEarlierToken ??= MoveAsync();

        async Task MoveAsync()
        {
            var store = await credentials;
            var token = DriveToken.Deserialize(store.Get(DriveApp.CredentialAccount));
            store.Remove(DriveApp.CredentialAccount);
            if (token is not null && !signIn.IsConnected && storage.Get(AccountKey) is null)
            {
                storage.Set(AccountKey, token.Account ?? string.Empty);
            }
        }
    }
}
