namespace PolhemMd.GoogleDrive;

/// <summary>A page of the items Drive lists for a query.</summary>
internal sealed class DriveFileList
{
    public string? NextPageToken { get; set; }

    public List<DriveFileMetadata>? Files { get; set; }
}
