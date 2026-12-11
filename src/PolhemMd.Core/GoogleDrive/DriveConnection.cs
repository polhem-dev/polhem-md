namespace PolhemMd.GoogleDrive;

/// <summary>Where the app's connection to Google Drive stands, which the Connections page shows.</summary>
internal enum DriveConnection
{
    /// <summary>Never connected, or disconnected by the user.</summary>
    NotConnected,

    /// <summary>Connected, as far as the kept tokens tell.</summary>
    Connected,

    /// <summary>
    /// The connection stopped working, as when the refresh token ran out; the user reconnects. The app never opens the
    /// browser for it by itself.
    /// </summary>
    ReconnectNeeded,
}
