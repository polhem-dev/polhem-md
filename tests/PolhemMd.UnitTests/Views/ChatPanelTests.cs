using System.Globalization;
using System.Text.Json;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.AI;
using Polhem.Chat;
using PolhemMd.AI;
using PolhemMd.Credentials;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Theme;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

[Collection(nameof(PolhemMd.UnitTests.Localization.InterfaceLanguageTests))]
public sealed class ChatPanelTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "Without a model the chat shows how to connect one, and the window still edits")]
    public async Task NoModel()
    {
        var appSession = NewAppSession(model: false, client: null);
        var window = appSession.NewWindow();
        await window.Workbench.ChatPanel.UpdateModelAsync();

        Assert.False(window.Workbench.ChatPanel.HasModel);
        Assert.True(window.Workbench.ChatPanel.ShowsConnectHint);
        Assert.False(window.Workbench.ChatPanel.ShowsConversation);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "While the model's key is still being read, the chat shows neither the conversation nor the hint to connect a model")]
    public async Task NothingWhileConnecting()
    {
        using var store = new WaitingCredentialStore();
        var appSession = NewAppSession(model: true, client: new ScriptedChatClient(), store);
        var window = appSession.NewWindow();
        Dispatcher.UIThread.RunJobs();

        Assert.False(window.Workbench.ChatPanel.ShowsConversation);
        Assert.False(window.Workbench.ChatPanel.ShowsConnectHint);

        store.Release();
        await window.Workbench.ChatPanel.Connecting;
        Assert.True(window.Workbench.ChatPanel.ShowsConversation);
        Assert.False(window.Workbench.ChatPanel.ShowsConnectHint);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The model's propose_edits call shows the edits in the editor without changing the text")]
    public async Task ProposeEditsShowsReview()
    {
        var path = _temp.File("doc.md", "# Notes\n\nThis sentence is far too long for what it says.\n");
        var arguments = new Dictionary<string, object?>
        {
            ["edits"] = JsonSerializer.SerializeToElement(new[]
            {
                new { original = "This sentence is far too long for what it says.", replacement = "This is short." },
                new { original = "missing text", replacement = "x" },
            }),
        };
        var model = new ScriptedChatClient(
            ScriptedChatClient.Call(AssistantInstructions.ProposeEditsToolName, arguments),
            ScriptedChatClient.Text("I proposed a shorter sentence."));
        var appSession = NewAppSession(model: true, client: model);
        var window = appSession.NewWindow();
        await window.Workbench.ActiveDocument.LoadFileAsync(path);
        await window.Workbench.ChatPanel.UpdateModelAsync();

        await window.Workbench.ChatPanel.Runner!.SendAsync("Make it shorter");
        Dispatcher.UIThread.RunJobs();

        var edit = Assert.Single(window.Workbench.ActiveDocument.Review.Pending());
        Assert.Equal("This is short.", edit.Replacement);
        Assert.Equal("# Notes\n\nThis sentence is far too long for what it says.\n", window.Workbench.ActiveDocument.Document.Text);

        // The document went with the request as context, and the tool's result told the model what could not be placed.
        var firstRequest = model.Requests[0];
        Assert.Contains(firstRequest, m => m.Text.Contains("far too long", StringComparison.Ordinal));
        var toolResult = model.Requests[1].SelectMany(m => m.Contents).OfType<FunctionResultContent>().Single();
        Assert.Contains("missing text", toolResult.Result?.ToString(), StringComparison.Ordinal);
        Assert.Equal(AssistantInstructions.Text, model.Options[0]?.Instructions);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A document that takes the window starts a new conversation")]
    public async Task NewDocumentNewConversation()
    {
        var model = new ScriptedChatClient(ScriptedChatClient.Text("Hello."));
        var appSession = NewAppSession(model: true, client: model);
        var window = appSession.NewWindow();
        await window.Workbench.ChatPanel.UpdateModelAsync();
        await window.Workbench.ChatPanel.Runner!.SendAsync("Hi");
        Assert.NotEmpty(window.Workbench.ChatPanel.Runner.Conversation.Entries);

        await window.Workbench.ActiveDocument.LoadFileAsync(_temp.File("other.md", "other"));

        Assert.Empty(window.Workbench.ChatPanel.Runner!.Conversation.Entries);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The chat can switch to another model and keeps the conversation, and offers the commands")]
    public async Task SwitchModel()
    {
        var appSession = NewAppSession(model: true, client: null);
        var second = new ModelSettings { Name = "Second", BaseUrl = "http://localhost:2/v1", ModelName = "b" };
        appSession.Settings.Models.Add(second);
        var used = new List<string>();
        appSession.CreateChatClient = (model, _) =>
        {
            used.Add(model.Name);
            return new ScriptedChatClient(ScriptedChatClient.Text($"Hello from {model.Name}."));
        };
        var window = appSession.NewWindow();
        await window.Workbench.ChatPanel.UpdateModelAsync();
        await window.Workbench.ChatPanel.Runner!.SendAsync("Hi");

        await window.Workbench.ChatPanel.UseModelAsync(second.Id);
        await window.Workbench.ChatPanel.Runner!.SendAsync("Hi again");

        Assert.Equal(second.Id, window.Workbench.ChatPanel.ModelId);
        Assert.Equal("Second", used[^1]);
        var replies = window.Workbench.ChatPanel.Runner.Conversation.History.Where(m => m.Role == ChatRole.Assistant).Select(m => m.Text);
        Assert.Equal(["Hello from Test.", "Hello from Second."], replies);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The chat attaches files: with Apple's on-device model only what it reads, and another model gets the defaults back")]
    public async Task AppleAttachments()
    {
        var appSession = NewAppSession(model: true, client: null);
        var apple = new ModelSettings { Name = "Apple", BaseUrl = ModelSettings.AppleOnDeviceUrl, ModelName = "apple-on-device" };
        appSession.Settings.Models.Add(apple);
        appSession.CreateChatClient = (model, _) => model.IsAppleOnDevice
            ? new AppleModelChatClient(new ScriptedChatClient(ScriptedChatClient.Text("x")), () => Polhem.AI.Apple.AppleIntelligenceAvailability.Available, () => false)
            : new ScriptedChatClient(ScriptedChatClient.Text("x"));
        var window = appSession.NewWindow();
        await window.Workbench.ChatPanel.UpdateModelAsync();
        var defaults = new ChatAttachmentLimits().AllowedMediaTypes;
        Assert.True(window.Workbench.ChatPanel.AllowsAttachments);
        Assert.Equal(defaults, window.Workbench.ChatPanel.AttachmentLimits.AllowedMediaTypes);

        await window.Workbench.ChatPanel.UseModelAsync(apple.Id);
        Assert.True(window.Workbench.ChatPanel.AttachmentLimits.AllowedMediaTypes.SetEquals(
            [ChatAttachmentLimits.PlainText, ChatAttachmentLimits.Markdown, ChatAttachmentLimits.Csv, ChatAttachmentLimits.Json]));

        await window.Workbench.ChatPanel.UseModelAsync(appSession.Settings.Models[0].Id);
        Assert.Equal(defaults, window.Workbench.ChatPanel.AttachmentLimits.AllowedMediaTypes);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A chat follows the default model until a model is chosen for it")]
    public async Task FollowsDefault()
    {
        var appSession = NewAppSession(model: true, client: null);
        var second = new ModelSettings { Name = "Second", BaseUrl = "http://localhost:2/v1", ModelName = "b" };
        appSession.Settings.Models.Add(second);
        appSession.CreateChatClient = (_, _) => new ScriptedChatClient(ScriptedChatClient.Text("x"));
        var window = appSession.NewWindow();
        await window.Workbench.ChatPanel.UpdateModelAsync();
        Assert.Equal(appSession.Settings.Models[0].Id, window.Workbench.ChatPanel.ModelId);

        appSession.Settings.DefaultModelId = second.Id;
        await window.Workbench.ChatPanel.UpdateModelAsync();
        Assert.Equal(second.Id, window.Workbench.ChatPanel.ModelId);

        await window.Workbench.ChatPanel.UseModelAsync(appSession.Settings.Models[0].Id);
        appSession.Settings.DefaultModelId = second.Id;
        await window.Workbench.ChatPanel.UpdateModelAsync();
        Assert.Equal(appSession.Settings.Models[0].Id, window.Workbench.ChatPanel.ModelId);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A document's conversation is kept and shown again when the document is opened again")]
    public async Task KeepsConversation()
    {
        var first = _temp.File("first.md", "first");
        var second = _temp.File("second.md", "second");
        var appSession = NewAppSession(model: true, client: new ScriptedChatClient(ScriptedChatClient.Text("Hello.")));
        var window = appSession.NewWindow();
        await window.Workbench.ActiveDocument.LoadFileAsync(first);
        await window.Workbench.ChatPanel.UpdateModelAsync();
        await window.Workbench.ChatPanel.Runner!.SendAsync("Hi");
        Dispatcher.UIThread.RunJobs();

        await window.Workbench.ActiveDocument.LoadFileAsync(second);
        Assert.Empty(window.Workbench.ChatPanel.Runner!.Conversation.History);
        await window.Workbench.ActiveDocument.LoadFileAsync(first);
        var history = window.Workbench.ChatPanel.Runner!.Conversation.History;
        Assert.Equal(2, history.Count);
        Assert.EndsWith("Hi", history[0].Text, StringComparison.Ordinal);
        Assert.Equal("Hello.", history[1].Text);
        window.Close();

        // A new window, as after the app restarts, shows it too.
        var again = appSession.NewWindow();
        await again.Workbench.ActiveDocument.LoadFileAsync(first);
        await again.Workbench.ChatPanel.UpdateModelAsync();
        Assert.Equal(2, again.Workbench.ChatPanel.Runner!.Conversation.History.Count);

        again.Workbench.ChatPanel.NewChat();
        Assert.Empty(again.Workbench.ChatPanel.Runner.Conversation.History);
        Assert.Null(appSession.ChatHistory.Load(first));
        again.Close();
    }

    [AvaloniaFact(DisplayName = "Files included from the sidebar go with a message for the model to read, the open document's text as it is now")]
    public async Task ReferenceDocuments()
    {
        var current = _temp.File("current.md", "current text");
        var other = _temp.File("other.md", "other text on disk");
        var openElsewhere = _temp.File("open.md", "saved text");
        var model = new ScriptedChatClient(ScriptedChatClient.Text("OK."));
        var appSession = NewAppSession(model: true, client: model);
        var window = appSession.NewWindow();
        await window.Workbench.ActiveDocument.LoadFileAsync(current);
        await window.Workbench.ChatPanel.UpdateModelAsync();
        var otherWindow = appSession.NewWindow();
        await otherWindow.Workbench.ActiveDocument.LoadFileAsync(openElsewhere);
        otherWindow.Workbench.ActiveDocument.Editor.Markdown = "unsaved text";
        appSession.Settings.AutoSave = false;

        window.Workbench.Sidebar.SetIncluded(other, true);
        window.Workbench.Sidebar.SetIncluded(openElsewhere, true);
        window.Workbench.Sidebar.SetIncluded(current, true);
        await window.Workbench.ChatPanel.Runner!.SendAsync("Compare them");

        var request = string.Join("\n", model.Requests[0].Select(m => m.Text));
        Assert.Contains("other text on disk", request, StringComparison.Ordinal);
        Assert.Contains("unsaved text", request, StringComparison.Ordinal);
        Assert.Contains("Reference: other.md", request, StringComparison.Ordinal);
        Assert.DoesNotContain("Reference: current.md", request, StringComparison.Ordinal);

        window.Workbench.ChatPanel.ContextChoice.SelectedIndex = 2;
        await window.Workbench.ChatPanel.Runner.SendAsync("Without context");
        Assert.DoesNotContain("other text on disk", model.Requests[1][^1].Text, StringComparison.Ordinal);
        otherWindow.Close();
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A follow-up prompt sends the document's current text once, not the copy an earlier prompt carried")]
    public async Task DocumentSentOnce()
    {
        var path = _temp.File("doc.md", "first draft\n");
        var model = new ScriptedChatClient(ScriptedChatClient.Text("OK."));
        var appSession = NewAppSession(model: true, client: model);
        var window = appSession.NewWindow();
        await window.Workbench.ActiveDocument.LoadFileAsync(path);
        await window.Workbench.ChatPanel.UpdateModelAsync();

        await window.Workbench.ChatPanel.Runner!.SendAsync("Review it");
        window.Workbench.ActiveDocument.Editor.Markdown = "second draft\n";
        await window.Workbench.ChatPanel.Runner.SendAsync("And now?");

        var request = string.Join("\n", model.Requests[1].Select(m => m.Text));
        Assert.DoesNotContain("first draft", request, StringComparison.Ordinal);
        Assert.Contains("second draft", request, StringComparison.Ordinal);
        Assert.Contains("Document: doc.md", model.Requests[1][0].Text, StringComparison.Ordinal);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The tool that proposes edits is offered only once the model has seen the document")]
    public async Task EditToolNeedsDocument()
    {
        var path = _temp.File("doc.md", "Some text.\n");
        var model = new ScriptedChatClient(ScriptedChatClient.Text("One."), ScriptedChatClient.Text("Two."), ScriptedChatClient.Text("Three."));
        var appSession = NewAppSession(model: true, client: model);
        var window = appSession.NewWindow();
        await window.Workbench.ActiveDocument.LoadFileAsync(path);
        await window.Workbench.ChatPanel.UpdateModelAsync();
        static bool OffersEdits(ChatOptions? options) =>
            options?.Tools?.Any(t => t.Name == AssistantInstructions.ProposeEditsToolName) == true;

        window.Workbench.ChatPanel.ContextChoice.SelectedIndex = 2;
        await window.Workbench.ChatPanel.Runner!.SendAsync("Hello");
        window.Workbench.ChatPanel.ContextChoice.SelectedIndex = 1;
        await window.Workbench.ChatPanel.Runner.SendAsync("Shorten it");
        window.Workbench.ChatPanel.ContextChoice.SelectedIndex = 2;
        await window.Workbench.ChatPanel.Runner.SendAsync("Once more");

        Assert.False(OffersEdits(model.Options[0]));
        Assert.True(OffersEdits(model.Options[1]));
        Assert.True(OffersEdits(model.Options[2]));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "In Read the model is offered no edits and is told to point to Edit, and offered them again in Edit")]
    public async Task ReadOffersNoEdits()
    {
        var path = _temp.File("doc.md", "Some text.\n");
        var model = new ScriptedChatClient(ScriptedChatClient.Text("One."), ScriptedChatClient.Text("Two."));
        var appSession = NewAppSession(model: true, client: model);
        var window = appSession.NewWindow();
        await window.Workbench.ActiveDocument.LoadFileAsync(path);
        await window.Workbench.ChatPanel.UpdateModelAsync();
        window.Workbench.ChatPanel.ContextChoice.SelectedIndex = 1;
        static bool OffersEdits(ChatOptions? options) =>
            options?.Tools?.Any(t => t.Name == AssistantInstructions.ProposeEditsToolName) == true;

        window.Workbench.SetMode(DocumentMode.Read);
        await window.Workbench.ChatPanel.Runner!.SendAsync("Shorten it");
        window.Workbench.SetMode(DocumentMode.Edit);
        await window.Workbench.ChatPanel.Runner.SendAsync("Shorten it");

        Assert.False(OffersEdits(model.Options[0]));
        Assert.Contains(AssistantInstructions.Reading("Edit"), model.Options[0]!.Instructions, StringComparison.Ordinal);
        Assert.True(OffersEdits(model.Options[1]));
        Assert.DoesNotContain(AssistantInstructions.Reading("Edit"), model.Options[1]!.Instructions, StringComparison.Ordinal);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The model is told the names of Edit and of File > Save As as the interface shows them in its language")]
    public async Task HintsUseInterfaceNames()
    {
        const string page = "https://example.test/notes.md";
        var path = _temp.File("doc.md", "Some text.\n");
        var model = new ScriptedChatClient(ScriptedChatClient.Text("One."), ScriptedChatClient.Text("Two."));
        var appSession = NewAppSession(model: true, client: model);
        appSession.Http = new FakeHttpHandler().Text(page, "# Notes\n").Client();
        var window = appSession.NewWindow();
        await window.Workbench.ActiveDocument.LoadFileAsync(path);
        await window.Workbench.ChatPanel.UpdateModelAsync();
        window.Workbench.ChatPanel.ContextChoice.SelectedIndex = 1;
        try
        {
            Loc.SetCulture(CultureInfo.GetCultureInfo("zh-TW"));
            window.Workbench.SetMode(DocumentMode.Read);
            await window.Workbench.ChatPanel.Runner!.SendAsync("Shorten it");
            await appSession.OpenAddressAsync(new Uri(page), window.Workbench);
            window.Workbench.ChatPanel.ContextChoice.SelectedIndex = 1;
            await window.Workbench.ChatPanel.Runner!.SendAsync("Shorten it");
        }
        finally
        {
            Loc.SetCulture(CultureInfo.GetCultureInfo("en-US"));
        }

        Assert.Contains(AssistantInstructions.Reading("編輯"), model.Options[0]!.Instructions, StringComparison.Ordinal);
        Assert.Contains(AssistantInstructions.ReadOnly("檔案", "另存新檔"), model.Options[1]!.Instructions, StringComparison.Ordinal);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "What goes with a message shows as the choice's icon, and its tooltip and accessible name say the choice in the interface language")]
    public void ContextChoiceShowsIcon()
    {
        var appSession = NewAppSession(model: false, client: null);
        var window = appSession.NewWindow();
        var choice = window.Workbench.ChatPanel.ContextChoice;

        Assert.IsType<IconGlyph>(choice.Content);
        Assert.Equal("What is sent to the model with your message: Selection or document", ToolTip.GetTip(choice));
        choice.SelectedIndex = 2;
        Assert.Equal(AppIcons.FileX, ((IconGlyph)choice.Content!).Icon);
        Assert.Equal("What is sent to the model with your message: No context", AutomationProperties.GetName(choice));
        try
        {
            Loc.SetCulture(CultureInfo.GetCultureInfo("zh-TW"));
            Assert.Equal("隨訊息一起送給模型的內容：不附內容", ToolTip.GetTip(choice));
        }
        finally
        {
            Loc.SetCulture(CultureInfo.GetCultureInfo("en-US"));
        }
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The suggestions and the empty conversation's text in Read ask about the document, and in Edit offer changes to it")]
    public void SuggestionsFollowMode()
    {
        var appSession = NewAppSession(model: false, client: null);
        var window = appSession.NewWindow();

        window.Workbench.SetMode(DocumentMode.Read);
        Assert.Equal(["Summarize this document", "Explain the main points", "List the conclusions and to-dos"], window.Workbench.ChatPanel.Suggestions);
        Assert.Equal("Ask for a summary, an explanation or a discussion. To have changes proposed, switch to Edit.", window.Workbench.ChatPanel.EmptyText);
        window.Workbench.SetMode(DocumentMode.Edit);
        Assert.Equal(["Summarize this document", "Suggest a clearer title", "Fix spelling and grammar"], window.Workbench.ChatPanel.Suggestions);
        Assert.Equal("Or ask for a change: proposed changes show in the editor for you to accept or reject.", window.Workbench.ChatPanel.EmptyText);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A document from the web is offered no edits in Read or Edit, and the model and the empty conversation point to Save As")]
    public async Task WebDocumentPointsToSaveAs()
    {
        const string page = "https://example.test/notes.md";
        var model = new ScriptedChatClient(ScriptedChatClient.Text("One."), ScriptedChatClient.Text("Two."));
        var appSession = NewAppSession(model: true, client: model);
        appSession.Http = new FakeHttpHandler().Text(page, "# Notes\n").Client();
        var window = appSession.NewWindow();
        await appSession.OpenAddressAsync(new Uri(page), window.Workbench);
        await window.Workbench.ChatPanel.UpdateModelAsync();
        window.Workbench.ChatPanel.ContextChoice.SelectedIndex = 1;
        static bool OffersEdits(ChatOptions? options) =>
            options?.Tools?.Any(t => t.Name == AssistantInstructions.ProposeEditsToolName) == true;

        Assert.Equal(DocumentMode.Read, window.Workbench.Mode);
        Assert.Contains("Save As keeps a copy to edit", window.Workbench.ChatPanel.EmptyText, StringComparison.Ordinal);
        await window.Workbench.ChatPanel.Runner!.SendAsync("Shorten it");
        window.Workbench.SetMode(DocumentMode.Edit);
        Assert.Contains("Save As keeps a copy to edit", window.Workbench.ChatPanel.EmptyText, StringComparison.Ordinal);
        Assert.Equal("Summarize this document", window.Workbench.ChatPanel.Suggestions!.First());
        await window.Workbench.ChatPanel.Runner.SendAsync("Shorten it");

        Assert.All(model.Options, o => Assert.False(OffersEdits(o)));
        Assert.All(model.Options, o => Assert.Contains(AssistantInstructions.ReadOnly("File", "Save As"), o!.Instructions, StringComparison.Ordinal));
        Assert.All(model.Options, o => Assert.DoesNotContain(AssistantInstructions.Reading("Edit"), o!.Instructions, StringComparison.Ordinal));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The model reads a web page whose address the user wrote, and the call shows the address")]
    public async Task ReadsWebPage()
    {
        var model = new ScriptedChatClient(
            ScriptedChatClient.Text("Hello."),
            ScriptedChatClient.Call(AssistantInstructions.ReadWebPageToolName, new Dictionary<string, object?> { ["url"] = "https://example.com/post" }),
            ScriptedChatClient.Text("It is about birds."));
        var appSession = NewAppSession(model: true, client: model);
        appSession.Http = new FakeHttpHandler().Text("https://example.com/post", "<p>Birds fly south.</p>", "text/html").Client();
        var window = appSession.NewWindow();
        await window.Workbench.ChatPanel.UpdateModelAsync();
        static bool OffersWeb(ChatOptions? options) =>
            options?.Tools?.Any(t => t.Name == AssistantInstructions.ReadWebPageToolName) == true;
        window.Workbench.ChatPanel.ContextChoice.SelectedIndex = 2;

        await window.Workbench.ChatPanel.Runner!.SendAsync("Hi");
        await window.Workbench.ChatPanel.Runner.SendAsync("Summarize https://example.com/post");

        Assert.False(OffersWeb(model.Options[0]));
        Assert.True(OffersWeb(model.Options[1]));
        var toolResult = model.Requests[2].SelectMany(m => m.Contents).OfType<FunctionResultContent>().Single();
        Assert.Contains("Birds fly south.", toolResult.Result?.ToString(), StringComparison.Ordinal);
        var call = window.Workbench.ChatPanel.Runner.Conversation.Entries.OfType<ToolCallEntry>().Single();
        Assert.Equal("Reading https://example.com/post", call.Title);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Where the app cannot read web pages, the model is not offered the tool and is told it cannot read them")]
    public async Task NoWebPages()
    {
        var model = new ScriptedChatClient(ScriptedChatClient.Text("I cannot read web pages here."));
        var appSession = new AppSession(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()))
        {
            ReadsWebPages = false,
        };
        appSession.Settings.Mode = DocumentMode.Edit;
        appSession.Settings.Models = [new ModelSettings { Name = "Test", BaseUrl = "http://localhost:1/v1", ModelName = "test" }];
        appSession.CreateChatClient = (_, _) => model.AsBuilder().UseFunctionInvocation().Build();
        var window = appSession.NewWindow();
        await window.Workbench.ChatPanel.UpdateModelAsync();

        await window.Workbench.ChatPanel.Runner!.SendAsync("Summarize https://example.com/post");

        var options = Assert.Single(model.Options);
        Assert.DoesNotContain(options!.Tools ?? [], t => t.Name == AssistantInstructions.ReadWebPageToolName);
        Assert.EndsWith(AssistantInstructions.NoWebPagesText, options.Instructions, StringComparison.Ordinal);
        window.Close();
    }

    [Fact(DisplayName = "A tool call is shown by what it does, and an unknown tool by its name")]
    public void ToolCallTitles()
    {
        Assert.Equal("Proposing changes", ChatPanel.DescribeToolCall(new FunctionCallContent("1", AssistantInstructions.ProposeEditsToolName)));
        Assert.Null(ChatPanel.DescribeToolCall(new FunctionCallContent("2", AssistantInstructions.ReadWebPageToolName)));
        Assert.Null(ChatPanel.DescribeToolCall(new FunctionCallContent("3", "other")));
    }

    [AvaloniaFact(DisplayName = "A new document's conversation is kept once Save As gives it a file")]
    public async Task KeepsAfterSaveAs()
    {
        var appSession = NewAppSession(model: true, client: new ScriptedChatClient(ScriptedChatClient.Text("Hello.")));
        var window = appSession.NewWindow();
        await window.Workbench.ChatPanel.UpdateModelAsync();
        await window.Workbench.ChatPanel.Runner!.SendAsync("Hi");
        var path = Path.Combine(_temp.Path, "saved.md");

        window.Workbench.ActiveDocument.Document.SaveAs(path);
        window.Workbench.ChatPanel.OnDocumentSaved(window.Workbench.ActiveDocument, path);

        Assert.Equal(2, appSession.ChatHistory.Load(path)?.Count);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The chat's header has icon buttons for a new chat and for hiding the panel, which hides it")]
    public void HeaderButtons()
    {
        var appSession = NewAppSession(model: true, client: new ScriptedChatClient(ScriptedChatClient.Text("Hello.")));
        appSession.Settings.ShowChat = true;
        var window = appSession.NewWindow();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var buttons = window.Workbench.ChatPanel.GetVisualDescendants().OfType<PolhemMd.Theme.IconButton>().ToList();
        Assert.Contains(buttons, b => Avalonia.Automation.AutomationProperties.GetName(b) == "New Chat");
        var hide = Assert.Single(buttons, b => Avalonia.Automation.AutomationProperties.GetName(b) == "Hide AI Chat");

        hide.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));

        Assert.False(window.Workbench.ChatPanel.IsVisible);
        Assert.False(appSession.Settings.ShowChat);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Showing the chat puts the caret in its prompt box")]
    public void ShowingFocusesPrompt()
    {
        var appSession = NewAppSession(model: true, client: new ScriptedChatClient(ScriptedChatClient.Text("Hello.")));
        var window = appSession.NewWindow();
        window.Show();
        Dispatcher.UIThread.RunJobs();

        window.Workbench.ToggleChat();
        Dispatcher.UIThread.RunJobs();

        var prompt = window.Workbench.ChatPanel.GetVisualDescendants().OfType<Polhem.Chat.Avalonia.ChatPromptBox>().Single();
        Assert.True(prompt.IsFocused);
        window.Close();
    }

    private AppSession NewAppSession(bool model, IChatClient? client, ICredentialStore? store = null)
    {
        var appSession = new AppSession(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult(store ?? new InMemoryCredentialStore()));
        // Edits are proposed only in Edit; the tests of Read switch to it themselves.
        appSession.Settings.Mode = DocumentMode.Edit;
        if (model)
        {
            appSession.Settings.Models = [new ModelSettings { Name = "Test", BaseUrl = "http://localhost:1/v1", ModelName = "test" }];
        }
        if (client is not null)
        {
            appSession.CreateChatClient = (_, _) => client.AsBuilder().UseFunctionInvocation().Build();
        }
        return appSession;
    }

    /// <summary>A store whose reads wait, as the Keychain does while its prompt is open, until <see cref="Release"/>.</summary>
    private sealed class WaitingCredentialStore : ICredentialStore, IDisposable
    {
        private readonly ManualResetEventSlim _released = new();

        public string Description => "Waiting";

        public bool IsPersistent => false;

        public string? Get(string account)
        {
            _released.Wait(TimeSpan.FromSeconds(10));
            return null;
        }

        public void Set(string account, string secret)
        {
        }

        public void Remove(string account)
        {
        }

        public void Release() => _released.Set();

        public void Dispose() => _released.Dispose();
    }
}
