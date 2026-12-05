using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;
using Polhem.AI.Apple;

namespace PolhemMd.AI;

/// <summary>
/// Passes requests to Apple's on-device model and turns its failures into messages for the user, in the interface
/// language, with what to do about them: the chat and the inline commands show an error's message as it is. The web
/// page tool is left out, since a page would not fit in the model's small context, and the model is told so.
/// </summary>
internal sealed class AppleModelChatClient(IChatClient inner, Func<AppleIntelligenceAvailability> availability) : DelegatingChatClient(inner)
{
    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.GetResponseAsync(messages, WithoutWebPages(options), cancellationToken);
        }
        catch (AppleIntelligenceException ex)
        {
            throw Translate(ex);
        }
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await using var updates = base.GetStreamingResponseAsync(messages, WithoutWebPages(options), cancellationToken).GetAsyncEnumerator(cancellationToken);
        while (true)
        {
            bool more;
            try
            {
                more = await updates.MoveNextAsync();
            }
            catch (AppleIntelligenceException ex)
            {
                throw Translate(ex);
            }
            if (!more)
            {
                break;
            }
            yield return updates.Current;
        }
    }

    internal static ChatOptions? WithoutWebPages(ChatOptions? options)
    {
        if (options?.Tools?.Any(IsWebPages) != true)
        {
            return options;
        }
        var plain = options.Clone();
        plain.Tools = [.. options.Tools.Where(t => !IsWebPages(t))];
        plain.Instructions += AssistantInstructions.NoWebPagesText;
        return plain;
    }

    private static bool IsWebPages(AITool tool) => string.Equals(tool.Name, AssistantInstructions.ReadWebPageToolName, StringComparison.Ordinal);

    // An InvalidOperationException is what the chat and the inline commands already show the message of.
    private InvalidOperationException Translate(AppleIntelligenceException ex) => new(AppleModelMessages.Error(ex, availability), ex);
}
