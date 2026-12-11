using System.Text.Json.Serialization;

namespace PolhemMd.GitHub;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(GitHubToken))]
internal sealed partial class GitHubTokenJsonContext : JsonSerializerContext;
