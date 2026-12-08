namespace PolhemMd.GoogleDrive;

/// <summary>What became of a text uploaded to a Drive file.</summary>
/// <param name="Saved">
/// The file as it is after the upload, or <see langword="null"/> when the file had changed on Drive since it was read,
/// and nothing was uploaded.
/// </param>
internal sealed record DriveSaveResult(DriveFileContent? Saved)
{
    /// <summary>Whether the file changed on Drive since it was read, which is a conflict when there are local changes.</summary>
    public bool IsConflict => Saved is null;
}
