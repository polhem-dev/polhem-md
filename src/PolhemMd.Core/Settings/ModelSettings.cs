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

    /// <summary>The address that stands for Apple's on-device model, which has no server.</summary>
    public const string AppleOnDeviceUrl = "apple:on-device";

    /// <summary>Whether the model has what a request needs; the API key is optional, as local servers take none.</summary>
    [JsonIgnore]
    public bool IsComplete =>
        !string.IsNullOrWhiteSpace(ModelName) && Uri.TryCreate(BaseUrl, UriKind.Absolute, out var uri) && IsAddress(uri);

    /// <summary>Whether the model is Apple's on-device model rather than a server.</summary>
    [JsonIgnore]
    public bool IsAppleOnDevice => string.Equals(BaseUrl.Trim(), AppleOnDeviceUrl, StringComparison.OrdinalIgnoreCase);

    public static bool IsHttp(Uri uri) => uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps;

    /// <summary>Whether an address can be used for a model: a server's, or the one for Apple's on-device model.</summary>
    public static bool IsAddress(Uri uri) =>
        IsHttp(uri) || string.Equals(uri.OriginalString, AppleOnDeviceUrl, StringComparison.OrdinalIgnoreCase);
}
