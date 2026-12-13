using System.Text.Json.Serialization;

namespace PolhemMd.Credentials;

/// <summary>The JSON of the secrets <see cref="SiteCredentialStore"/> keeps, generated so it works trimmed.</summary>
[JsonSerializable(typeof(Dictionary<string, string>))]
internal sealed partial class CredentialJsonContext : JsonSerializerContext;
