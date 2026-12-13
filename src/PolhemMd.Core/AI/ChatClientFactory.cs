using System.ClientModel;
using System.ClientModel.Primitives;
using Microsoft.Extensions.AI;
using OpenAI;
using PolhemMd.Settings;

namespace PolhemMd.AI;

/// <summary>Connects a model the user configured, the way Polhem.Chat's README and gallery do.</summary>
internal static class ChatClientFactory
{
    /// <summary>
    /// The key sent to a server that takes none, such as a local Ollama or LM Studio. The OpenAI client refuses an empty
    /// key, and such servers ignore whatever is sent.
    /// </summary>
    internal const string PlaceholderKey = "not-needed";

    /// <summary>
    /// The header without which Anthropic's API refuses a request from a web page: its answer to the browser's preflight
    /// then allows no origin (polhem-dev/polhem-md#244). Outside a browser no preflight is sent and the header changes
    /// nothing.
    /// </summary>
    internal const string AnthropicBrowserAccessHeader = "anthropic-dangerous-direct-browser-access";

    /// <summary>
    /// A client for the model's OpenAI-compatible Chat Completions endpoint, wrapped so the model can call the tools
    /// given in the chat options. A model that refuses tools is sent its requests again without them.
    /// </summary>
    public static IChatClient Create(ModelSettings model, string? apiKey) => Create(model, apiKey, s_transport.Value);

    /// <summary>
    /// The transport every model's client sends through outside the browser, made once so they share its connections.
    /// </summary>
    private static readonly Lazy<PipelineTransport?> s_transport = new(() => CreateHandler(OperatingSystem.IsBrowser()) is { } handler
        ? new HttpClientPipelineTransport(new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan })
        : null);

    /// <summary>
    /// The handler the models' requests go through: <see cref="SocketsHttpHandler"/>, as for documents, or
    /// <see langword="null"/> in the browser, where the client's own default goes through <c>fetch</c>.
    /// </summary>
    /// <remarks>
    /// The default on Android and iOS is the platform's handler, which refuses plain <c>http</c> unless the app opts out,
    /// so a model on the local network, such as Ollama or LM Studio, could not be reached there
    /// (polhem-dev/polhem-md#279).
    /// </remarks>
    internal static HttpMessageHandler? CreateHandler(bool browser) => browser ? null : new SocketsHttpHandler();

    /// <summary>
    /// A client as <see cref="Create(ModelSettings, string?)"/> makes it, sending its requests through
    /// <paramref name="transport"/>, or through the OpenAI client's own default when it is <see langword="null"/>; for tests.
    /// </summary>
    internal static IChatClient Create(ModelSettings model, string? apiKey, PipelineTransport? transport)
    {
        if (model.IsAppleOnDevice)
        {
            // The on-device client returns the model's tool calls for the caller to run, as the services' clients do.
            var apple = new Polhem.AI.Apple.AppleIntelligenceChatClient();
            return apple.AsBuilder()
                .UseFunctionInvocation()
                .Use(inner => new AppleModelChatClient(inner, apple.GetAvailability, apple.SupportsImages))
                .Build();
        }

        var options = new OpenAIClientOptions { Endpoint = new Uri(model.BaseUrl) };
        if (transport is not null)
        {
            options.Transport = transport;
        }
        if (string.Equals(options.Endpoint.Host, "api.anthropic.com", StringComparison.OrdinalIgnoreCase))
        {
            options.AddPolicy(new RequestHeaderPolicy(AnthropicBrowserAccessHeader, "true"), PipelinePosition.PerCall);
        }
        var openAi = new OpenAIClient(new ApiKeyCredential(string.IsNullOrWhiteSpace(apiKey) ? PlaceholderKey : apiKey), options);
        return openAi.GetChatClient(model.ModelName).AsIChatClient().AsBuilder()
            .UseFunctionInvocation()
            .Use(inner => new ToolFallbackChatClient(inner))
            .Build();
    }
}
