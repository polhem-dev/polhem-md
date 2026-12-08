using System.Text.Json.Serialization;

namespace PolhemMd.GoogleDrive;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(DriveToken))]
[JsonSerializable(typeof(DriveDraft))]
[JsonSerializable(typeof(DriveFileMetadata))]
[JsonSerializable(typeof(DriveAbout))]
[JsonSerializable(typeof(DriveErrorResponse))]
internal sealed partial class DriveJsonContext : JsonSerializerContext;
