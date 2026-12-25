using PolhemMd.SignIn;

namespace PolhemMd.GitHub;

/// <summary>The user's sign-in to GitHub in the web app, which <see cref="WebSignIn"/> does.</summary>
internal sealed class GitHubWebSession(WebSignIn signIn) : IGitHubSession, IDisposable
{
    /// <inheritdoc/>
    public event EventHandler? Changed
    {
        add => signIn.Changed += value;
        remove => signIn.Changed -= value;
    }

    /// <inheritdoc/>
    public bool ConnectsWithCode => false;

    /// <inheritdoc/>
    public Task<bool> IsSignedInAsync() => Task.FromResult(signIn.IsConnected);

    /// <inheritdoc/>
    public async Task<string> AccessTokenAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await signIn.AccessTokenAsync(cancellationToken);
        }
        catch (WebSignInException ex)
        {
            throw Failed(ex);
        }
    }

    /// <inheritdoc/>
    public async Task ConnectAsync(Action<GitHubDeviceCode?> progress, CancellationToken cancellationToken)
    {
        // WARNING: nothing may be awaited before this, or the browser no longer takes the popup for the user's click.
        try
        {
            await signIn.ConnectAsync(pick: null, () => progress(null), cancellationToken);
        }
        catch (WebSignInException ex)
        {
            throw Failed(ex);
        }
    }

    /// <inheritdoc/>
    public async Task<bool> RefusedAsync(string accessToken)
    {
        try
        {
            return await signIn.RefusedAsync(accessToken);
        }
        catch (WebSignInException ex)
        {
            throw Failed(ex);
        }
    }

    /// <inheritdoc/>
    public Task SignOutAsync() => signIn.SignOutAsync();

    /// <summary>Finishes with the service what an earlier run of the app did not get to finish.</summary>
    public Task StartAsync() => signIn.StartAsync();

    /// <summary>Has the service keep the sign-in as long as the user now lets it, after they changed that.</summary>
    public Task KeepChangedAsync() => signIn.KeepChangedAsync();

    public void Dispose() => signIn.Dispose();

    private static GitHubException Failed(WebSignInException ex) =>
        new(ex.SignInNeeded ? GitHubFailure.SignInNeeded : GitHubFailure.Other, ex.Message, ex);
}
