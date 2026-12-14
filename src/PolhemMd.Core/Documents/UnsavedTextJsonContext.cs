using System.Text.Json.Serialization;

namespace PolhemMd.Documents;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(UnsavedText))]
internal sealed partial class UnsavedTextJsonContext : JsonSerializerContext;
