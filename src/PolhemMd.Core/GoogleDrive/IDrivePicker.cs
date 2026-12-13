namespace PolhemMd.GoogleDrive;

/// <summary>
/// A sign-in whose picker can show on its own, with an access token the app already holds. <see cref="DriveSession"/>
/// then picks without asking Google for access again, as the browser's popup otherwise would each time.
/// </summary>
internal interface IDrivePicker
{
    /// <summary>
    /// Shows the picker with <paramref name="accessToken"/>, offering what <paramref name="pick"/> says. The result
    /// carries no token: the app keeps the one it holds.
    /// </summary>
    Task<DriveAuthorization> PickAsync(string accessToken, DrivePick pick, CancellationToken cancellationToken);
}
