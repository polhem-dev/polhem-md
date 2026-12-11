namespace PolhemMd.Settings;

/// <summary>
/// A starting point for a model's settings: a known service's address, and for a local server a model name it accepts.
/// Hosted services leave the model name to the user, as their model lists change often.
/// </summary>
internal sealed record ModelPreset(string Name, string BaseUrl, string ModelName)
{
    /// <summary>
    /// Services with an OpenAI-compatible Chat Completions endpoint, the hosted ones first, and on a Mac that can run it
    /// Apple's on-device model.
    /// </summary>
    public static IReadOnlyList<ModelPreset> All { get; } = Create(AI.AppleModelSupport.SupportedHere);

    /// <summary>The templates, with Apple's on-device model when <paramref name="appleSupported"/> is set.</summary>
    internal static IReadOnlyList<ModelPreset> Create(bool appleSupported) =>
    [
        new("OpenAI", "https://api.openai.com/v1", ""),
        new("Claude", "https://api.anthropic.com/v1", "claude-opus-5-5"),
        new("Meta", "https://api.meta.ai/v1", ""),
        new("OpenRouter", "https://openrouter.ai/api/v1", ""),
        new("Ollama", "http://localhost:11434/v1", "llama3.2"),
        new("LM Studio", "http://localhost:1234/v1", "local-model"),
        .. appleSupported
            ? [new ModelPreset("Apple Intelligence", ModelSettings.AppleOnDeviceUrl, "apple-on-device")]
            : Array.Empty<ModelPreset>(),
    ];
}
