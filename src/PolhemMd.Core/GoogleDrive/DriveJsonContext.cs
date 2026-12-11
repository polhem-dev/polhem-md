using System.Text.Json.Serialization;

namespace PolhemMd.GoogleDrive;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(DriveToken))]
[JsonSerializable(typeof(DriveDraft))]
[JsonSerializable(typeof(DriveFileMetadata))]
[JsonSerializable(typeof(DriveAbout))]
[JsonSerializable(typeof(DriveErrorResponse))]
[JsonSerializable(typeof(DriveFileList))]
[JsonSerializable(typeof(DriveNewItem))]
internal sealed partial class DriveJsonContext : JsonSerializerContext;
