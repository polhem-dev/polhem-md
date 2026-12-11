namespace PolhemMd.GoogleDrive;

/// <summary>Why a request to Google Drive failed, which decides what the app offers the user next.</summary>
internal enum DriveFailure
{
    /// <summary>Drive could not be reached, or answered with an error the app has no remedy for; trying later may help.</summary>
    Other,

    /// <summary>
    /// The app is not connected, or the connection stopped working; the user reconnects on the Connections page. The app
    /// never opens the browser for it by itself.
    /// </summary>
    ReconnectNeeded,

    /// <summary>The file was deleted or put in the trash, or the app may no longer reach it.</summary>
    NotFound,
}
