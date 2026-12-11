using System.Text.Json.Serialization;

namespace PolhemMd.Settings;

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(AppSettings))]
[JsonSerializable(typeof(RecentDocument))]
internal sealed partial class SettingsJsonContext : JsonSerializerContext;
