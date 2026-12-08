namespace PolhemMd.GoogleDrive;

/// <summary>The fields of a Drive file resource the app asks for.</summary>
internal sealed class DriveFileMetadata
{
    public string? Id { get; set; }

    public string? Name { get; set; }

    public string? MimeType { get; set; }

    public string? HeadRevisionId { get; set; }

    public string? Md5Checksum { get; set; }

    /// <summary>The size of the content in bytes, which Drive gives as a string.</summary>
    [System.Text.Json.Serialization.JsonNumberHandling(System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString)]
    public long? Size { get; set; }

    public bool Trashed { get; set; }

    /// <summary>
    /// The revision the file's content is at: its head revision, or else the checksum of its content, both of which
    /// change with the content and not with the name.
    /// </summary>
    public string? Revision => HeadRevisionId ?? Md5Checksum;
}
