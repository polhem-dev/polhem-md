namespace PolhemMd.GoogleDrive;

/// <summary>A folder on Google Drive the app may reach.</summary>
/// <param name="Id">The folder's ID, which stays the same when it is renamed or moved.</param>
/// <param name="Name">The folder's name.</param>
internal sealed record DriveFolder(string Id, string Name)
{
    /// <summary>The ID of the folder it is in, when Drive gave it.</summary>
    public string? Parent { get; init; }
}
