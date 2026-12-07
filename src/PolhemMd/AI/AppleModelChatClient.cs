using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;
using Polhem.AI.Apple;
using Polhem.Chat;

namespace PolhemMd.AI;

/// <summary>
/// Passes requests to Apple's on-device model and turns its failures into messages for the user, in the interface
/// language, with what to do about them: the chat and the inline commands show an error's message as it is. The web
/// page tool is left out, since a page would not fit in the model's small context, and the model is told so.
/// </summary>
internal sealed class AppleModelChatClient(
    IChatClient inner, Func<AppleIntelligenceAvailability> availability, Func<bool> supportsImages) : DelegatingChatClient(inner)
{
    /// <summary>
    /// The files the chat may attach for this model: pictures where it reads them, and text files, which it reads as
    /// text. It reads no other files, such as PDF. Whether it reads pictures is asked each time, since it can change
    /// while the app runs.
    /// </summary>
    public ChatAttachmentLimits AttachmentLimits()
    {
        var limits = new ChatAttachmentLimits();
        limits.AllowedMediaTypes.Clear();
        if (supportsImages())
        {
            limits.AllowedMediaTypes.UnionWith([ChatAttachmentLimits.Png, ChatAttachmentLimits.Jpeg, ChatAttachmentLimits.Gif, ChatAttachmentLimits.WebP]);
        }
        limits.AllowedMediaTypes.UnionWith([ChatAttachmentLimits.PlainText, ChatAttachmentLimits.Markdown, ChatAttachmentLimits.Csv, ChatAttachmentLimits.Json]);
        return limits;
    }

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
        catch (NotSupportedException ex)
        {
            throw Translate(ex, messages);
        }
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        IAsyncEnumerator<ChatResponseUpdate> enumerator;
        try
        {
            // The on-device client throws for content it cannot send when it is called, before the first update.
            enumerator = base.GetStreamingResponseAsync(messages, WithoutWebPages(options), cancellationToken).GetAsyncEnumerator(cancellationToken);
        }
        catch (NotSupportedException ex)
        {
            throw Translate(ex, messages);
        }
        await using var updates = enumerator;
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
            catch (NotSupportedException ex)
            {
                throw Translate(ex, messages);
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

    private static InvalidOperationException Translate(NotSupportedException ex, IEnumerable<ChatMessage> messages) =>
        new(AppleModelMessages.Unsupported(ex, messages), ex);
}
