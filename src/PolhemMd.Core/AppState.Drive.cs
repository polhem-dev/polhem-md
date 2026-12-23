namespace PolhemMd;

internal abstract partial class AppState
{
    private GoogleDrive.IDriveSession? _driveSession;

    /// <summary>
    /// The app's connection to Google Drive, made when first needed, unless a front end or a test gives its own. A build without the
    /// client secret Google requires has a session that cannot connect.
    /// </summary>
    public GoogleDrive.IDriveSession DriveSession
    {
        get => _driveSession ??= new GoogleDrive.DriveSession(CredentialStore, CreateDriveSignIn(), TimeProvider.System);
        internal set => _driveSession = value;
    }

    /// <summary>Calls Google Drive as the connected account.</summary>
    public GoogleDrive.DriveClient DriveClient => new(Http, DriveSession);

    /// <summary>The texts of Drive files read to search a Drive workspace, by revision, so a file is read once while it does not change.</summary>
    public GoogleDrive.DriveTextCache DriveTexts { get; } = new();

    /// <summary>
    /// Connects Google Drive in the browser, as the user asked on the Connections page or with a command that picks from
    /// Drive, and reads the account once connected. Returns how the authorization ended.
    /// </summary>
    /// <param name="pick">What Google's picker offers after the consent, if it shows.</param>
    public async Task<GoogleDrive.DriveAuthorization> ConnectDriveAsync(GoogleDrive.DrivePick pick)
    {
        var authorization = await DriveSession.AuthorizeAsync(pick);
        // The web app can be connected although picking was cancelled or failed.
        if (authorization.Status == GoogleDrive.DriveAuthorizationStatus.Authorized
            || (await DriveSession.ConnectionAsync() == GoogleDrive.DriveConnection.Connected && await DriveSession.AccountAsync() is null))
        {
            try
            {
                if (await DriveClient.AccountAsync(CancellationToken.None) is { } account)
                {
                    await DriveSession.SetAccountAsync(account);
                }
            }
            catch (GoogleDrive.DriveException)
            {
                // The connection works without the account's name; the card shows it without one.
            }
        }
        return authorization;
    }
}
