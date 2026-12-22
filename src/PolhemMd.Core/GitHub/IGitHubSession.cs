namespace PolhemMd.GitHub;

/// <summary>The user's sign-in to GitHub, however the app got it.</summary>
internal interface IGitHubSession
{
    /// <summary>Raised on the thread that signed in or out, after the sign-in changed.</summary>
    event EventHandler? Changed;

    /// <summary>
    /// Whether connecting gives a code the user enters on GitHub; without one, GitHub opens in a popup, which the browser
    /// allows only from a click.
    /// </summary>
    bool ConnectsWithCode { get; }

    /// <summary>Whether the user is signed in, as far as the app knows without asking.</summary>
    Task<bool> IsSignedInAsync();

    /// <summary>A token to send with a request, renewed first when it is about to run out.</summary>
    /// <exception cref="GitHubException">
    /// The user is not signed in, or the sign-in ran out (<see cref="GitHubFailure.SignInNeeded"/>), or the token could
    /// not be renewed for now, which leaves the user signed in.
    /// </exception>
    Task<string> AccessTokenAsync(CancellationToken cancellationToken);

    /// <summary>Signs the user in, and returns once they are.</summary>
    /// <param name="progress">
    /// Called with the code to enter on GitHub, when <see cref="ConnectsWithCode"/>; with <see langword="null"/> once the
    /// popup is done and connecting only has to be finished, which cannot be stopped.
    /// </param>
    /// <param name="cancellationToken">Stops connecting.</param>
    /// <exception cref="GitHubException">Connecting failed, or the user declined.</exception>
    /// <exception cref="OperationCanceledException">Connecting was cancelled, or the user closed the popup.</exception>
    Task ConnectAsync(Action<GitHubDeviceCode?> progress, CancellationToken cancellationToken);

    /// <summary>
    /// Takes note that GitHub refused a token this session gave. Returns whether another one is ready to try; without one,
    /// the user is signed out.
    /// </summary>
    /// <param name="accessToken">The token GitHub refused.</param>
    Task<bool> RefusedAsync(string accessToken);

    /// <summary>Forgets the sign-in, after the user signed out.</summary>
    Task SignOutAsync();
}
