using System.Text.Json.Serialization;

namespace PolhemMd.GoogleDrive;

/// <summary>The metadata of a file or folder the app creates on Drive.</summary>
internal sealed class DriveNewItem
{
    public string Name { get; set; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MimeType { get; set; }

    public List<string> Parents { get; set; } = [];
}
