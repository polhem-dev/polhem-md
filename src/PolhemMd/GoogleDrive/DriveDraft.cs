namespace PolhemMd.GoogleDrive;

/// <summary>The changes to a Drive file not yet uploaded, as <see cref="DriveDraftStore"/> keeps them.</summary>
internal sealed class DriveDraft
{
    public string FileId { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    /// <summary>The revision the file was at when the changes began.</summary>
    public string Revision { get; set; } = string.Empty;

    public bool HasBom { get; set; }

    /// <summary>The file's text at that revision.</summary>
    public string Original { get; set; } = string.Empty;

    /// <summary>The user's text.</summary>
    public string Text { get; set; } = string.Empty;
}
