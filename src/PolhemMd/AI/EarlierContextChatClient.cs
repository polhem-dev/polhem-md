using System.Text;
using Microsoft.Extensions.AI;
using Polhem.Chat;

namespace PolhemMd.AI;

/// <summary>
/// Sends the document and the other context of earlier prompts by their labels alone, so a conversation about a long
/// document does not carry a full copy of it for every prompt. The latest prompt that carries the document or a
/// selection of it keeps its context in full, and so does every prompt after it. The conversation kept on disk and
/// shown in the chat is not changed; only the request is.
/// </summary>
/// <remarks>
/// Polhem.Chat joins a prompt's context into the prompt's text before the request reaches a client, so the context is
/// found again by rebuilding each block the conversation holds, in the format of Polhem.Chat's <c>PromptContextRecord</c>.
/// A block that does not match is sent in full. <c>EarlierContextChatClientTests.MatchesPackageFormat</c> sends a real
/// conversation through <see cref="ChatRunner"/> and fails when the package's format no longer matches.
/// </remarks>
/// <param name="inner">The client that sends the request.</param>
/// <param name="conversation">The conversation whose prompts' context is looked for in the request.</param>
/// <param name="isDocument">Whether a context's label is that of the document or a selection of it.</param>
internal sealed class EarlierContextChatClient(IChatClient inner, ChatConversation conversation, Func<string, bool> isDocument)
    : DelegatingChatClient(inner)
{
    /// <summary>What the model reads in place of a context that a later prompt carries again.</summary>
    internal const string Omitted = "Sent with this earlier prompt and not repeated; a later prompt carries the current text.";

    /// <summary>The client that sends the request.</summary>
    public IChatClient Inner => InnerClient;

    /// <summary>Returns the client a runner's client sends through, which is the client itself unless it is wrapped.</summary>
    public static IChatClient Unwrap(IChatClient client) => client is EarlierContextChatClient wrapped ? wrapped.Inner : client;

    public override Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        base.GetResponseAsync(Trim(messages), options, cancellationToken);

    public override IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        base.GetStreamingResponseAsync(Trim(messages), options, cancellationToken);

    /// <summary>Returns the request with the context of prompts before the latest one that carries the document shortened.</summary>
    internal List<ChatMessage> Trim(IEnumerable<ChatMessage> messages)
    {
        var request = messages.ToList();
        // Longest first, so a block whose text happens to begin another block's is not taken for it.
        var blocks = conversation.Entries.OfType<UserPromptEntry>()
            .SelectMany(p => p.Context)
            .Select(c => (c.Label, Block: Block(c.Label, c.Text)))
            .DistinctBy(b => b.Block, StringComparer.Ordinal)
            .OrderByDescending(b => b.Block.Length)
            .ToList();
        if (blocks.Count == 0)
        {
            return request;
        }
        var found = request.Select(m => m.Role == ChatRole.User ? Leading(m, blocks) : (Labels: [], Length: 0)).ToList();
        var latest = found.FindLastIndex(f => f.Labels.Any(isDocument));
        for (var i = 0; i < latest; i++)
        {
            if (found[i].Labels.Count > 0)
            {
                request[i] = Shorten(request[i], found[i].Labels, found[i].Length);
            }
        }
        return request;
    }

    /// <summary>The context blocks a prompt's text starts with: their labels, and how many characters they take.</summary>
    private static (List<string> Labels, int Length) Leading(ChatMessage message, List<(string Label, string Block)> blocks)
    {
        List<string> labels = [];
        if (message.Contents.FirstOrDefault() is not TextContent { Text: { } text })
        {
            return (labels, 0);
        }
        var position = 0;
        while (blocks.FirstOrDefault(b => text.AsSpan(position).StartsWith(b.Block, StringComparison.Ordinal)) is { Block: not null } match)
        {
            labels.Add(match.Label);
            position += match.Block.Length;
        }
        return (labels, position);
    }

    private static ChatMessage Shorten(ChatMessage message, List<string> labels, int length)
    {
        var text = new StringBuilder();
        foreach (var label in labels)
        {
            text.Append(Block(label, Omitted));
        }
        text.Append(message.Contents[0] is TextContent first ? first.Text.AsSpan(length) : []);
        List<AIContent> contents = [new TextContent(text.ToString()), .. message.Contents.Skip(1)];
        return new ChatMessage(message.Role, contents)
        {
            AuthorName = message.AuthorName,
            CreatedAt = message.CreatedAt,
            MessageId = message.MessageId,
            AdditionalProperties = message.AdditionalProperties,
        };
    }

    /// <summary>A context as Polhem.Chat writes it ahead of the prompt's text.</summary>
    private static string Block(string label, string text)
    {
        var block = new StringBuilder("<context label=\"").Append(EscapeAttribute(label)).Append("\">\n").Append(text);
        if (!text.EndsWith('\n'))
        {
            block.Append('\n');
        }
        return block.Append("</context>\n\n").ToString();
    }

    private static string EscapeAttribute(string label) => label
        .Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("\"", "&quot;", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal)
        .Replace("\r", " ", StringComparison.Ordinal)
        .Replace("\n", " ", StringComparison.Ordinal);
}
