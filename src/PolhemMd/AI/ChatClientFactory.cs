using System.ClientModel;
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
    /// A client for the model's OpenAI-compatible Chat Completions endpoint, wrapped so the model can call the tools
    /// given in the chat options. A model that refuses tools is sent its requests again without them.
    /// </summary>
    public static IChatClient Create(ModelSettings model, string? apiKey)
    {
        if (model.IsAppleOnDevice)
        {
            // The on-device client does not take tools yet, so requests go without them from the start: the user can
            // chat, without proposed edits or web pages.
            var apple = new Polhem.AI.Apple.AppleIntelligenceChatClient();
            return apple.AsBuilder()
                .Use(inner => new ToolFallbackChatClient(inner, toolsRefused: true))
                .Use(inner => new AppleModelChatClient(inner, apple.GetAvailability))
                .Build();
        }

        var openAi = new OpenAIClient(
            new ApiKeyCredential(string.IsNullOrWhiteSpace(apiKey) ? PlaceholderKey : apiKey),
            new OpenAIClientOptions { Endpoint = new Uri(model.BaseUrl) });
        return openAi.GetChatClient(model.ModelName).AsIChatClient().AsBuilder()
            .UseFunctionInvocation()
            .Use(inner => new ToolFallbackChatClient(inner))
            .Build();
    }
}
