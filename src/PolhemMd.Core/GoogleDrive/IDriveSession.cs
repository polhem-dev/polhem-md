namespace PolhemMd.GoogleDrive;

/// <summary>
/// The app's connection to Google Drive, and the one authorization in the browser that may run at a time:
/// <see cref="DriveSession"/> keeps the tokens itself, and <see cref="DriveWebSession"/>, in the web app, leaves them to the
/// sign-in service.
/// </summary>
/// <remarks>
/// IMPORTANT: nothing here opens the browser except <see cref="AuthorizeAsync"/>, which only a user's action calls. A
/// connection that stops working only changes <see cref="ConnectionAsync"/> to <see cref="DriveConnection.ReconnectNeeded"/>,
/// so a wrong judgement can never start a loop of sign-ins.
/// </remarks>
internal interface IDriveSession
{
    /// <summary>Raised, on any thread, after the connection changed.</summary>
    event EventHandler? Changed;

    /// <summary>Whether this build can connect at all.</summary>
    bool IsAvailable { get; }

    /// <summary>Whether an authorization is waiting for the user in the browser.</summary>
    bool IsAuthorizing { get; }

    /// <summary>Where the connection stands, as far as the app knows without asking.</summary>
    Task<DriveConnection> ConnectionAsync();

    /// <summary>The connected account's email address, when it is known.</summary>
    Task<string?> AccountAsync();

    /// <summary>
    /// Whether the account is still to be read although the last authorization did not end as authorized: the web app can
    /// be connected while picking was cancelled or failed.
    /// </summary>
    bool LacksAccount { get; }

    /// <summary>
    /// Connects in the browser when that is needed, shows Google's picker offering what <paramref name="pick"/> says, and
    /// keeps the connection. While one authorization runs, another call gets the same one rather than a second browser
    /// page, or, when it asks to pick something else, ends at once as cancelled. Cancelling, or running out of time, ends
    /// it without trying again.
    /// </summary>
    Task<DriveAuthorization> AuthorizeAsync(DrivePick pick);

    /// <summary>Stops the authorization waiting in the browser, if any; it ends as cancelled.</summary>
    void CancelAuthorization();

    /// <summary>Keeps the account's email address, read once connected.</summary>
    Task SetAccountAsync(string account);

    /// <summary>
    /// A token to send with a request, renewed first when it is about to run out, or when Drive just refused
    /// <paramref name="refused"/>.
    /// </summary>
    /// <exception cref="DriveException">
    /// The app is not connected, or the connection stopped working (<see cref="DriveFailure.ReconnectNeeded"/>); or the
    /// token could not be renewed for now.
    /// </exception>
    Task<string> AccessTokenAsync(CancellationToken cancellationToken, string? refused = null);

    /// <summary>
    /// Forgets the connection on this device. Google's grant is not revoked: revoking one token revokes the app's access on
    /// every device of the account (polhem-dev/polhem-md#157).
    /// </summary>
    Task DisconnectAsync();
}
