using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;
using Polhem.AI.Apple;

namespace PolhemMd.AI;

/// <summary>
/// Passes requests to Apple's on-device model and turns its failures into messages for the user, in the interface
/// language, with what to do about them: the chat and the inline commands show an error's message as it is.
/// </summary>
internal sealed class AppleModelChatClient(IChatClient inner, Func<AppleIntelligenceAvailability> availability) : DelegatingChatClient(inner)
{
    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.GetResponseAsync(messages, options, cancellationToken);
        }
        catch (AppleIntelligenceException ex)
        {
            throw Translate(ex);
        }
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await using var updates = base.GetStreamingResponseAsync(messages, options, cancellationToken).GetAsyncEnumerator(cancellationToken);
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

    // An InvalidOperationException is what the chat and the inline commands already show the message of.
    private InvalidOperationException Translate(AppleIntelligenceException ex) => new(AppleModelMessages.Error(ex, availability), ex);
}
