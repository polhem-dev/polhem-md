namespace PolhemMd.GoogleDrive;

/// <summary>How an authorization in the browser ended.</summary>
internal enum DriveAuthorizationStatus
{
    /// <summary>The user allowed the app, and picked files when the picker was shown.</summary>
    Authorized,

    /// <summary>The user cancelled, or did not finish in time; nothing is tried again.</summary>
    Cancelled,

    /// <summary>Google refused, or the browser could not be opened or the code exchanged.</summary>
    Failed,
}
