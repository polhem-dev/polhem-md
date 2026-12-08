namespace PolhemMd.GoogleDrive;

/// <summary>A file on Google Drive, by its ID, and the revision it was at when it was read.</summary>
/// <param name="Id">The file's ID, which stays the same when the file is renamed or moved.</param>
/// <param name="Name">The file's name, with its extension.</param>
/// <param name="Revision">
/// The file's head revision, which changes with each upload of its content and not with a rename or a move.
/// </param>
internal sealed record DriveFile(string Id, string Name, string Revision)
{
    /// <summary>The size of the content in bytes, when Drive gave it.</summary>
    public long? Size { get; init; }

    /// <summary>
    /// The ID of the folder the file is in, when Drive gave it, which decides whether the file is part of a Drive
    /// workspace and where the images pasted into it go.
    /// </summary>
    public string? Parent { get; init; }
}
