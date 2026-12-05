using System.ClientModel;
using System.Net;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace PolhemMd.AI;

/// <summary>
/// Sends a request again without its tools when the model refused it for having them, as a search model or a small
/// local model does, and sends every later request without them; the user can still chat, without proposed edits or
/// web pages.
/// </summary>
internal sealed class ToolFallbackChatClient(IChatClient inner, bool toolsRefused = false) : DelegatingChatClient(inner)
{
    private volatile bool _toolsRefused = toolsRefused;

    /// <summary>Whether the model refused tools, so requests go without them.</summary>
    public bool ToolsRefused => _toolsRefused;

    /// <summary>
    /// Whether an error is the service refusing a request because it offered tools: OpenAI answers
    /// <c>tools is not supported in this model</c>, and Ollama that the model <c>does not support tools</c>. The service's
    /// words are looked for in the error's message, where the OpenAI client puts them, and in the response itself.
    /// </summary>
    internal static bool IsToolsRefusal(Exception exception)
    {
        if (exception is not ClientResultException { Status: (int)HttpStatusCode.BadRequest or (int)HttpStatusCode.NotFound or (int)HttpStatusCode.UnprocessableEntity } refusal)
        {
            return false;
        }
        return SaysToolsUnsupported(refusal.Message) || SaysToolsUnsupported(ResponseText(refusal));
    }

    private static bool SaysToolsUnsupported(string text) =>
        text.Contains("tool", StringComparison.OrdinalIgnoreCase) && text.Contains("support", StringComparison.OrdinalIgnoreCase);

    private static string ResponseText(ClientResultException exception)
    {
        try
        {
            return exception.GetRawResponse()?.Content.ToString() ?? string.Empty;
        }
        catch (InvalidOperationException)
        {
            // A response that was streamed rather than kept has no content to read again.
            return string.Empty;
        }
    }

    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var request = messages as IList<ChatMessage> ?? [.. messages];
        if (!_toolsRefused && HasTools(options))
        {
            try
            {
                return await base.GetResponseAsync(request, options, cancellationToken);
            }
            catch (ClientResultException ex) when (IsToolsRefusal(ex))
            {
                _toolsRefused = true;
            }
        }
        return await base.GetResponseAsync(request, WithoutTools(options), cancellationToken);
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var request = messages as IList<ChatMessage> ?? [.. messages];
        if (!_toolsRefused && HasTools(options))
        {
            var updates = base.GetStreamingResponseAsync(request, options, cancellationToken).GetAsyncEnumerator(cancellationToken);
            var refused = false;
            try
            {
                // The service refuses before it streams anything, so only the first update can be the refusal.
                bool any;
                try
                {
                    any = await updates.MoveNextAsync();
                }
                catch (ClientResultException ex) when (IsToolsRefusal(ex))
                {
                    _toolsRefused = refused = true;
                    any = false;
                }
                while (any)
                {
                    yield return updates.Current;
                    any = await updates.MoveNextAsync();
                }
            }
            finally
            {
                await updates.DisposeAsync();
            }
            if (!refused)
            {
                yield break;
            }
        }
        await foreach (var update in base.GetStreamingResponseAsync(request, WithoutTools(options), cancellationToken))
        {
            yield return update;
        }
    }

    private static bool HasTools(ChatOptions? options) => options?.Tools is { Count: > 0 };

    /// <summary>
    /// The instructions with the part about the tools replaced by what a model without them is told; instructions that
    /// are not the app's own get that added instead.
    /// </summary>
    internal static string WithoutToolsInstructions(string? instructions) =>
        instructions is not null && instructions.Contains(AssistantInstructions.ToolsText, StringComparison.Ordinal)
            ? instructions.Replace(AssistantInstructions.ToolsText, AssistantInstructions.NoToolsText, StringComparison.Ordinal)
            : instructions + AssistantInstructions.NoToolsText;

    private static ChatOptions? WithoutTools(ChatOptions? options)
    {
        if (!HasTools(options))
        {
            return options;
        }
        var plain = options!.Clone();
        plain.Tools = null;
        plain.ToolMode = null;
        plain.AllowMultipleToolCalls = null;
        plain.Instructions = WithoutToolsInstructions(plain.Instructions);
        return plain;
    }
}
