using System.ClientModel;
using System.ClientModel.Primitives;
using Microsoft.Extensions.AI;
using PolhemMd.AI;
using PolhemMd.Settings;

namespace PolhemMd.UnitTests.AI;

public sealed class ToolFallbackChatClientTests
{
    private static readonly AITool s_tool = AIFunctionFactory.Create(() => "x", "some_tool");

    // The error as the client pipeline makes it by default, with the service's words only in the response.
    private static async Task<ClientResultException> Refusal(PipelineResponse response) => await ClientResultException.CreateAsync(response);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static ChatOptions WithTool() => new() { Instructions = "Be brief.", Tools = [s_tool] };

    [Fact(DisplayName = "A streamed request a model refused for its tools is sent again without them, and so is every later one")]
    public async Task StreamingResends()
    {
        var model = new RefusingClient(new ClientResultException(
            "HTTP 400 (invalid_request_error: )\n\ntools is not supported in this model", new FakeResponse(400, "tools is not supported in this model")));
        using var client = new ToolFallbackChatClient(model);

        var first = await client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Hi")], WithTool(), Ct).ToChatResponseAsync(Ct);
        var second = await client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Again")], WithTool(), Ct).ToChatResponseAsync(Ct);

        Assert.Equal("Answer 2", first.Text);
        Assert.Equal("Answer 3", second.Text);
        Assert.True(client.ToolsRefused);
        Assert.Equal(3, model.Options.Count);
        Assert.Null(model.Options[1]?.Tools);
        Assert.Null(model.Options[2]?.Tools);
        Assert.EndsWith(AssistantInstructions.NoToolsText, model.Options[1]?.Instructions, StringComparison.Ordinal);
        Assert.Equal("Hi", Assert.Single(model.Messages[1]).Text);
    }

    [Fact(DisplayName = "A request a model refused for its tools is sent again without them")]
    public async Task Resends()
    {
        var model = new RefusingClient(await Refusal(new FakeResponse(404, "registry.ollama.ai/library/gemma does not support tools")));
        using var client = new ToolFallbackChatClient(model);

        var response = await client.GetResponseAsync([new ChatMessage(ChatRole.User, "Hi")], WithTool(), Ct);

        Assert.Equal("Answer 2", response.Text);
        Assert.Null(model.Options[1]?.Tools);
    }

    [Fact(DisplayName = "Other errors, and requests without tools, pass through unchanged")]
    public async Task OtherErrors()
    {
        var model = new RefusingClient(await Refusal(new FakeResponse(401, "Incorrect API key provided")), refusals: 2);
        using var client = new ToolFallbackChatClient(model);

        await Assert.ThrowsAsync<ClientResultException>(() => client.GetResponseAsync([new ChatMessage(ChatRole.User, "Hi")], WithTool(), Ct));
        await Assert.ThrowsAsync<ClientResultException>(async () =>
        {
            await foreach (var _ in client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Hi")], WithTool(), Ct))
            {
            }
        });
        var plain = new ChatOptions { Instructions = "Be brief." };
        var response = await client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Hi")], plain, Ct).ToChatResponseAsync(Ct);

        Assert.False(client.ToolsRefused);
        Assert.Equal("Answer 3", response.Text);
        Assert.Same(plain, model.Options[2]);
        Assert.False(ToolFallbackChatClient.IsToolsRefusal(new InvalidOperationException("tools not supported")));
        Assert.False(ToolFallbackChatClient.IsToolsRefusal(new ClientResultException("Bad request", new UnbufferedResponse())));
    }

    [Fact(DisplayName = "A model a request with tools works for is streamed to as before")]
    public async Task ToolsAccepted()
    {
        var model = new RefusingClient(null);
        using var client = new ToolFallbackChatClient(model);

        var response = await client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Hi")], WithTool(), Ct).ToChatResponseAsync(Ct);

        Assert.Equal("Answer 1 more", response.Text);
        Assert.Same(s_tool, Assert.Single(model.Options[0]!.Tools!));
    }

    [Fact(DisplayName = "Without tools, the app's instructions lose the part about them rather than contradicting it")]
    public void InstructionsWithoutTools()
    {
        var instructions = ToolFallbackChatClient.WithoutToolsInstructions(AssistantInstructions.Text + "\nReading.");

        Assert.DoesNotContain(AssistantInstructions.ProposeEditsToolName, instructions, StringComparison.Ordinal);
        Assert.DoesNotContain(AssistantInstructions.ReadWebPageToolName, instructions, StringComparison.Ordinal);
        Assert.Contains(AssistantInstructions.NoToolsText, instructions, StringComparison.Ordinal);
        Assert.EndsWith("\nReading.", instructions, StringComparison.Ordinal);
        Assert.Equal("Be brief." + AssistantInstructions.NoToolsText, ToolFallbackChatClient.WithoutToolsInstructions("Be brief."));
    }

    [Fact(DisplayName = "A connected model's client sends requests again without tools when they are refused")]
    public void FactoryUsesFallback()
    {
        using var client = ChatClientFactory.Create(new ModelSettings { Name = "M", BaseUrl = "http://localhost:1/v1", ModelName = "m" }, null);

        Assert.NotNull(client.GetService<ToolFallbackChatClient>());
    }

    [Fact(DisplayName = "Outside the browser a model's requests go through SocketsHttpHandler, which the platform's http policy does not stop")]
    public void ModelsUseSocketsHandler()
    {
        using var handler = ChatClientFactory.CreateHandler(browser: false);

        Assert.IsType<SocketsHttpHandler>(handler);
        Assert.Null(ChatClientFactory.CreateHandler(browser: true));
    }

    [Theory(DisplayName = "Requests to Anthropic carry the header that lets a web page call it, and requests to other services do not")]
    [InlineData("https://api.anthropic.com/v1", true)]
    [InlineData("https://api.openai.com/v1", false)]
    public async Task AnthropicBrowserAccess(string baseUrl, bool expected)
    {
        using var handler = new RecordingHandler();
        using var http = new HttpClient(handler);
        using var client = ChatClientFactory.Create(
            new ModelSettings { Name = "M", BaseUrl = baseUrl, ModelName = "m" },
            "key",
            new System.ClientModel.Primitives.HttpClientPipelineTransport(http));

        await client.GetResponseAsync("Hi", cancellationToken: TestContext.Current.CancellationToken);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(expected, request.Headers.TryGetValues(ChatClientFactory.AnthropicBrowserAccessHeader, out var values) && values.Single() == "true");
    }

    /// <summary>Keeps the requests sent, and answers each with a short completion.</summary>
    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            const string json = """{"id":"c","object":"chat.completion","created":0,"model":"m","choices":[{"index":0,"message":{"role":"assistant","content":"Hello"},"finish_reason":"stop"}]}""";
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") });
        }
    }

    /// <summary>Refuses the first requests with the given error, then answers each with its number.</summary>
    private sealed class RefusingClient(Exception? refusal, int refusals = 1) : IChatClient
    {
        public List<ChatOptions?> Options { get; } = [];

        public List<List<ChatMessage>> Messages { get; } = [];

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            Record(messages, options);
            return Options.Count <= refusals && refusal is not null
                ? Task.FromException<ChatResponse>(refusal)
                : Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, $"Answer {Options.Count}")));
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            Record(messages, options);
            await Task.Yield();
            if (Options.Count <= refusals && refusal is not null)
            {
                throw refusal;
            }
            yield return new ChatResponseUpdate(ChatRole.Assistant, $"Answer {Options.Count}");
            if (refusal is null)
            {
                yield return new ChatResponseUpdate(ChatRole.Assistant, " more");
            }
        }

        private void Record(IEnumerable<ChatMessage> messages, ChatOptions? options)
        {
            Messages.Add([.. messages]);
            Options.Add(options);
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }

    /// <summary>An error response from a service, as the OpenAI client reports it.</summary>
    private sealed class FakeResponse(int status, string message) : PipelineResponse
    {
        private readonly BinaryData _content = BinaryData.FromString($$$"""{"error":{"message":"{{{message}}}"}}""");

        public override int Status => status;

        public override string ReasonPhrase => "Error";

        public override Stream? ContentStream { get; set; }

        public override BinaryData Content => _content;

        protected override PipelineResponseHeaders HeadersCore { get; } = new JsonHeaders();

        public override BinaryData BufferContent(CancellationToken cancellationToken = default) => _content;

        public override ValueTask<BinaryData> BufferContentAsync(CancellationToken cancellationToken = default) => new(_content);

        public override void Dispose()
        {
        }
    }

    /// <summary>A response whose content was streamed, so it cannot be read again.</summary>
    private sealed class UnbufferedResponse : PipelineResponse
    {
        public override int Status => 400;

        public override string ReasonPhrase => "Error";

        public override Stream? ContentStream { get; set; }

        public override BinaryData Content => throw new InvalidOperationException("Not buffered.");

        protected override PipelineResponseHeaders HeadersCore { get; } = new JsonHeaders();

        public override BinaryData BufferContent(CancellationToken cancellationToken = default) => throw new InvalidOperationException("Not buffered.");

        public override ValueTask<BinaryData> BufferContentAsync(CancellationToken cancellationToken = default) => throw new InvalidOperationException("Not buffered.");

        public override void Dispose()
        {
        }
    }

    private sealed class JsonHeaders : PipelineResponseHeaders
    {
        private static readonly KeyValuePair<string, string>[] s_headers = [new("Content-Type", "application/json")];

        public override bool TryGetValue(string name, out string? value)
        {
            value = s_headers.FirstOrDefault(h => string.Equals(h.Key, name, StringComparison.OrdinalIgnoreCase)).Value;
            return value is not null;
        }

        public override bool TryGetValues(string name, out IEnumerable<string>? values)
        {
            values = TryGetValue(name, out var value) ? [value!] : null;
            return values is not null;
        }

        public override IEnumerator<KeyValuePair<string, string>> GetEnumerator() => ((IEnumerable<KeyValuePair<string, string>>)s_headers).GetEnumerator();
    }
}
