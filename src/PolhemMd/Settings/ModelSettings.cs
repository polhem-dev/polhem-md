using System.Text.Json.Serialization;

namespace PolhemMd.Settings;

/// <summary>
/// An OpenAI-compatible chat model the user connects. The API key is not here: it lives in the system's credential
/// store under <see cref="CredentialAccount"/>.
/// </summary>
internal sealed class ModelSettings
{
    /// <summary>A stable key for the model, which names its API key in the credential store.</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string Name { get; set; } = string.Empty;

    public string BaseUrl { get; set; } = string.Empty;

    public string ModelName { get; set; } = string.Empty;

    [JsonIgnore]
    public string CredentialAccount => $"model:{Id}";

    /// <summary>Whether the model has what a request needs; the API key is optional, as local servers take none.</summary>
    [JsonIgnore]
    public bool IsComplete =>
        !string.IsNullOrWhiteSpace(ModelName) && Uri.TryCreate(BaseUrl, UriKind.Absolute, out var uri) && IsHttp(uri);

    public static bool IsHttp(Uri uri) => uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps;
}
