using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace PolhemMd.UnitTests;

/// <summary>A model that answers each request with the next scripted reply, and records what it was sent.</summary>
internal sealed class ScriptedChatClient(params ChatResponseUpdate[][] replies) : IChatClient
{
    private int _next;

    public List<List<ChatMessage>> Requests { get; } = [];

    public List<ChatOptions?> Options { get; } = [];

    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        GetStreamingResponseAsync(messages, options, cancellationToken).ToChatResponseAsync(cancellationToken);

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        Requests.Add([.. messages]);
        Options.Add(options);
        foreach (var update in replies[Math.Min(_next++, replies.Length - 1)])
        {
            await Task.Yield();
            yield return update;
        }
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }

    public static ChatResponseUpdate[] Text(string text) => [new(ChatRole.Assistant, text)];

    public static ChatResponseUpdate[] Call(string name, IDictionary<string, object?> arguments) =>
        [new(ChatRole.Assistant, [new FunctionCallContent("call-1", name, arguments)])];
}
