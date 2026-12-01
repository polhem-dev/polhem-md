using Microsoft.Extensions.AI;
using Polhem.Chat;
using PolhemMd.AI;

namespace PolhemMd.UnitTests.AI;

public sealed class EarlierContextChatClientTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static bool IsDocument(string label) => label.StartsWith("Document:", StringComparison.Ordinal);

    /// <summary>A runner whose prompts carry what <paramref name="contexts"/> gives for each, sent through the client under test.</summary>
    private static (ChatRunner Runner, ScriptedChatClient Model) Runner(Func<int, PromptContext[]> contexts)
    {
        var model = new ScriptedChatClient(ScriptedChatClient.Text("OK."));
        var runner = new ChatRunner(model);
        runner.Client = new EarlierContextChatClient(model, runner.Conversation, IsDocument);
        var prompt = 0;
        runner.MessageSending += (_, e) =>
        {
            foreach (var context in contexts(prompt++))
            {
                e.Context.Add(context);
            }
        };
        return (runner, model);
    }

    private static List<string> UserTexts(List<ChatMessage> request) =>
        [.. request.Where(m => m.Role == ChatRole.User).Select(m => m.Text)];

    [Fact(DisplayName = "Earlier prompts' document and references go by their labels alone, and the latest prompt's in full")]
    public async Task MatchesPackageFormat()
    {
        var (runner, model) = Runner(i =>
        [
            new($"Document: a & \"b\".md", $"version {i}\n"),
            new("Reference: other.md", $"reference {i}"),
        ]);

        await runner.SendAsync("First", Ct);
        await runner.SendAsync("Second", Ct);
        await runner.SendAsync("Third", Ct);

        var texts = UserTexts(model.Requests[2]);
        Assert.Equal(3, texts.Count);
        Assert.DoesNotContain("version 0", texts[0], StringComparison.Ordinal);
        Assert.DoesNotContain("reference 0", texts[0], StringComparison.Ordinal);
        Assert.DoesNotContain("version 1", texts[1], StringComparison.Ordinal);
        Assert.Contains(EarlierContextChatClient.Omitted, texts[0], StringComparison.Ordinal);
        Assert.Contains("label=\"Document: a &amp; &quot;b&quot;.md\"", texts[0], StringComparison.Ordinal);
        Assert.Contains("label=\"Reference: other.md\"", texts[0], StringComparison.Ordinal);
        Assert.EndsWith("First", texts[0], StringComparison.Ordinal);
        Assert.Contains("version 2", texts[2], StringComparison.Ordinal);
        Assert.Contains("reference 2", texts[2], StringComparison.Ordinal);
        Assert.DoesNotContain(EarlierContextChatClient.Omitted, texts[2], StringComparison.Ordinal);

        // The kept conversation still has every copy; only the request left them out.
        var kept = runner.Conversation.Entries.OfType<UserPromptEntry>().First();
        Assert.Equal("version 0\n", kept.Context[0].Text);
    }

    [Fact(DisplayName = "A later prompt without the document keeps the latest copy of it in full")]
    public async Task LatestDocumentKept()
    {
        var (runner, model) = Runner(i => i < 2 ? [new("Document: a.md", $"version {i}")] : []);

        await runner.SendAsync("First", Ct);
        await runner.SendAsync("Second", Ct);
        await runner.SendAsync("A question without context", Ct);

        var texts = UserTexts(model.Requests[2]);
        Assert.DoesNotContain("version 0", texts[0], StringComparison.Ordinal);
        Assert.Contains("version 1", texts[1], StringComparison.Ordinal);
        Assert.Equal("A question without context", texts[2]);
    }

    [Fact(DisplayName = "An earlier selection goes by its label once a later prompt carries the document, and a lone prompt is sent as it is")]
    public async Task OnlyEarlierPromptsShortened()
    {
        var (runner, model) = Runner(i => i == 0 ? [new("Selection", "picked words")] : [new("Document: a.md", "whole text")]);

        await runner.SendAsync("First", Ct);
        Assert.Contains("picked words", UserTexts(model.Requests[0])[0], StringComparison.Ordinal);

        await runner.SendAsync("Second", Ct);
        var texts = UserTexts(model.Requests[1]);
        Assert.DoesNotContain("picked words", texts[0], StringComparison.Ordinal);
        Assert.Contains("label=\"Selection\"", texts[0], StringComparison.Ordinal);
        Assert.Contains("whole text", texts[1], StringComparison.Ordinal);
    }
}
