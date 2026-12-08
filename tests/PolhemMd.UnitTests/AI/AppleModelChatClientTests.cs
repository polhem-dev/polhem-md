using Microsoft.Extensions.AI;
using Polhem.AI.Apple;
using Polhem.Chat;
using PolhemMd.AI;
using PolhemMd.Localization;
using PolhemMd.Settings;

namespace PolhemMd.UnitTests.AI;

public sealed class AppleModelChatClientTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "A failure of the on-device model is shown as a message saying what to do, streamed or not")]
    public async Task TranslatesFailures()
    {
        var failure = new AppleIntelligenceException(AppleIntelligenceErrorKind.ContextSizeExceeded, "Exceeded the context window size.");
        using var client = new AppleModelChatClient(new FailingClient(failure), () => AppleIntelligenceAvailability.Available, () => true);

        var whole = await Assert.ThrowsAsync<InvalidOperationException>(() => client.GetResponseAsync([new ChatMessage(ChatRole.User, "Hi")], null, Ct));
        var streamed = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await foreach (var _ in client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Hi")], null, Ct))
            {
            }
        });

        Assert.Equal(Loc.T(nameof(Strings.Apple_ContextExceeded)), whole.Message);
        Assert.Equal(whole.Message, streamed.Message);
        Assert.Same(failure, streamed.InnerException);
    }

    [Fact(DisplayName = "A reply the on-device model gives is passed on unchanged")]
    public async Task PassesReplies()
    {
        using var client = new AppleModelChatClient(
            new ScriptedChatClient([new ChatResponseUpdate(ChatRole.Assistant, "Hello")]), () => AppleIntelligenceAvailability.Available, () => true);

        var response = await client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Hi")], null, Ct).ToChatResponseAsync(Ct);

        Assert.Equal("Hello", response.Text);
    }

    [Fact(DisplayName = "A model that cannot be used says why, from what the system reports at the time")]
    public void UnavailableSaysWhy()
    {
        var asked = 0;
        var message = AppleModelMessages.Error(
            new AppleIntelligenceException(AppleIntelligenceErrorKind.Unavailable, "Unavailable."),
            () => { asked++; return AppleIntelligenceAvailability.AppleIntelligenceNotEnabled; });

        Assert.Equal(Loc.T(nameof(Strings.Apple_NotEnabled)), message);
        Assert.Equal(1, asked);
    }

    [Theory(DisplayName = "Each classified failure has its own message")]
    [InlineData(AppleIntelligenceErrorKind.GuardrailViolation, nameof(Strings.Apple_Guardrail))]
    [InlineData(AppleIntelligenceErrorKind.UnsupportedLanguage, nameof(Strings.Apple_UnsupportedLanguage))]
    [InlineData(AppleIntelligenceErrorKind.RateLimited, nameof(Strings.Apple_RateLimited))]
    [InlineData(AppleIntelligenceErrorKind.Refusal, nameof(Strings.Apple_Refusal))]
    [InlineData(AppleIntelligenceErrorKind.StreamRevised, nameof(Strings.Apple_StreamRevised))]
    public void Messages(AppleIntelligenceErrorKind kind, string key)
    {
        Assert.Equal(Loc.T(key), AppleModelMessages.Error(new AppleIntelligenceException(kind, "x"), () => AppleIntelligenceAvailability.Available));
    }

    [Fact(DisplayName = "An unclassified failure keeps the system's words, and each state of the model reads differently")]
    public void OtherMessages()
    {
        Assert.Equal(Loc.F(nameof(Strings.Apple_Failed), "Something broke."),
            AppleModelMessages.Error(new AppleIntelligenceException(AppleIntelligenceErrorKind.Failed, "Something broke."), () => AppleIntelligenceAvailability.Available));
        var states = Enum.GetValues<AppleIntelligenceAvailability>().Select(AppleModelMessages.Availability).ToList();
        Assert.Equal(states.Count, states.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact(DisplayName = "The on-device model's client runs the tools the model calls and turns its failures into messages")]
    public void FactoryTranslates()
    {
        using var client = ChatClientFactory.Create(new ModelSettings { Name = "Apple", BaseUrl = ModelSettings.AppleOnDeviceUrl, ModelName = "apple-on-device" }, null);

        Assert.NotNull(client.GetService<AppleModelChatClient>());
        Assert.NotNull(client.GetService<FunctionInvokingChatClient>());
        Assert.Null(client.GetService<ToolFallbackChatClient>());
    }

    [Fact(DisplayName = "The on-device model is offered edits but not web pages, and is told it cannot read them")]
    public async Task LeavesOutWebPages()
    {
        var edits = AIFunctionFactory.Create(() => "ok", AssistantInstructions.ProposeEditsToolName);
        var pages = AIFunctionFactory.Create(() => "page", AssistantInstructions.ReadWebPageToolName);
        var model = new ScriptedChatClient([new ChatResponseUpdate(ChatRole.Assistant, "Hi")]);
        using var client = new AppleModelChatClient(model, () => AppleIntelligenceAvailability.Available, () => true);
        var options = new ChatOptions { Instructions = AssistantInstructions.Text, Tools = [edits, pages] };

        await client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Hi")], options, Ct).ToChatResponseAsync(Ct);

        var sent = Assert.Single(model.Options)!;
        Assert.Same(edits, Assert.Single(sent.Tools!));
        Assert.EndsWith(AssistantInstructions.NoWebPagesText, sent.Instructions, StringComparison.Ordinal);
        Assert.Equal(2, options.Tools.Count);
        var withoutPages = new ChatOptions { Tools = [edits] };
        Assert.Same(withoutPages, AppleModelChatClient.WithoutWebPages(withoutPages));
    }

    [Theory(DisplayName = "Only a system or a Mac that cannot run the model rules it out; what the user can change does not")]
    [InlineData(AppleIntelligenceAvailability.Available, true)]
    [InlineData(AppleIntelligenceAvailability.AppleIntelligenceNotEnabled, true)]
    [InlineData(AppleIntelligenceAvailability.ModelNotReady, true)]
    [InlineData(AppleIntelligenceAvailability.Unknown, true)]
    [InlineData(AppleIntelligenceAvailability.UnsupportedPlatform, false)]
    [InlineData(AppleIntelligenceAvailability.DeviceNotEligible, false)]
    public void Supported(AppleIntelligenceAvailability availability, bool supported) =>
        Assert.Equal(supported, AppleModelSupport.IsSupported(availability));

    [Fact(DisplayName = "The on-device model's template is offered only where it can run")]
    public void Template()
    {
        Assert.Contains(ModelPreset.Create(appleSupported: true), p => p.BaseUrl == ModelSettings.AppleOnDeviceUrl);
        Assert.DoesNotContain(ModelPreset.Create(appleSupported: false), p => p.BaseUrl == ModelSettings.AppleOnDeviceUrl);
        Assert.Equal(ModelPreset.Create(false).Count + 1, ModelPreset.Create(true).Count);
    }

    [Fact(DisplayName = "The chat marks the on-device model where it cannot run, and names other models as they are")]
    public void ChatLabel()
    {
        var apple = new ModelSettings { Name = "Apple Intelligence", BaseUrl = ModelSettings.AppleOnDeviceUrl, ModelName = "apple-on-device" };
        var other = new ModelSettings { Name = "Ollama", BaseUrl = "http://localhost:11434/v1", ModelName = "llama3.2" };

        Assert.Equal("Apple Intelligence", PolhemMd.Views.ChatPanel.Label(apple, appleSupported: true));
        Assert.Equal(Loc.F(nameof(Strings.Chat_ModelNotHere), "Apple Intelligence"), PolhemMd.Views.ChatPanel.Label(apple, appleSupported: false));
        Assert.Equal("Ollama", PolhemMd.Views.ChatPanel.Label(other, appleSupported: false));
    }

    [Theory(DisplayName = "The chat attaches pictures for the on-device model only where it reads them, text files always, and no PDF")]
    [InlineData(true)]
    [InlineData(false)]
    public void AttachmentLimits(bool supportsImages)
    {
        using var client = new AppleModelChatClient(new ScriptedChatClient([]), () => AppleIntelligenceAvailability.Available, () => supportsImages);

        var allowed = client.AttachmentLimits().AllowedMediaTypes;

        string[] text = [ChatAttachmentLimits.PlainText, ChatAttachmentLimits.Markdown, ChatAttachmentLimits.Csv, ChatAttachmentLimits.Json];
        string[] pictures = [ChatAttachmentLimits.Png, ChatAttachmentLimits.Jpeg, ChatAttachmentLimits.Gif, ChatAttachmentLimits.WebP];
        Assert.True(allowed.SetEquals([.. text, .. supportsImages ? pictures : []]));
        Assert.DoesNotContain(ChatAttachmentLimits.Pdf, allowed);
    }

    [Theory(DisplayName = "A conversation with a file the on-device model cannot read says why and how to go on, streamed or not")]
    [InlineData("application/pdf", nameof(Strings.Apple_FileNotSupported))]
    [InlineData("image/png", nameof(Strings.Apple_PicturesNotSupported))]
    public async Task TranslatesUnsupportedFiles(string mediaType, string key)
    {
        var failure = new NotSupportedException("Not supported.");
        using var client = new AppleModelChatClient(new RefusingClient(failure), () => AppleIntelligenceAvailability.Available, () => false);
        List<ChatMessage> conversation =
        [
            new(ChatRole.User, [new TextContent("Read this"), new DataContent(new byte[] { 1 }, mediaType) { Name = "file" }]),
            new(ChatRole.Assistant, "Done."),
            new(ChatRole.User, [new TextContent("Text file"), new DataContent("a"u8.ToArray(), "text/plain") { Name = "notes.txt" }]),
        ];

        var whole = await Assert.ThrowsAsync<InvalidOperationException>(() => client.GetResponseAsync(conversation, null, Ct));
        var streamed = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await foreach (var _ in client.GetStreamingResponseAsync(conversation, null, Ct))
            {
            }
        });

        Assert.Equal(Loc.T(key), whole.Message);
        Assert.Equal(whole.Message, streamed.Message);
        Assert.Same(failure, streamed.InnerException);
    }

    [Fact(DisplayName = "Content the on-device model refuses for another reason keeps the client's words")]
    public async Task OtherUnsupportedContent()
    {
        using var client = new AppleModelChatClient(
            new RefusingClient(new NotSupportedException("No JSON without a schema.")), () => AppleIntelligenceAvailability.Available, () => true);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => client.GetResponseAsync([new ChatMessage(ChatRole.User, "Hi")], null, Ct));

        Assert.Equal(Loc.F(nameof(Strings.Apple_Failed), "No JSON without a schema."), error.Message);
    }

    private sealed class FailingClient(Exception failure) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            Task.FromException<ChatResponse>(failure);

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            throw failure;
#pragma warning disable CS0162 // Unreachable: the yield only makes this an iterator.
            yield break;
#pragma warning restore CS0162
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }

    /// <summary>Throws when called, before any update, as the on-device client does for content it cannot send.</summary>
    private sealed class RefusingClient(Exception failure) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            Task.FromException<ChatResponse>(failure);

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw failure;

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
