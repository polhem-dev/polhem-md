using System.Text.Json;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Microsoft.Extensions.AI;
using Polhem.Chat;
using PolhemMd.AI;
using PolhemMd.Credentials;
using PolhemMd.Settings;

namespace PolhemMd.UnitTests.Views;

public sealed class ChatPanelTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "Without a model the chat shows how to connect one, and the window still edits")]
    public async Task NoModel()
    {
        var workspace = NewWorkspace(model: false, client: null);
        var window = workspace.NewWindow();
        await window.ChatPanel.UpdateModelAsync();

        Assert.False(window.ChatPanel.HasModel);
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
        var workspace = NewWorkspace(model: true, client: model);
        var window = workspace.NewWindow();
        await window.LoadFileAsync(path);
        await window.ChatPanel.UpdateModelAsync();

        await window.ChatPanel.Runner!.SendAsync("Make it shorter");
        Dispatcher.UIThread.RunJobs();

        var edit = Assert.Single(window.Review.Pending);
        Assert.Equal("This is short.", edit.Replacement);
        Assert.Equal("# Notes\n\nThis sentence is far too long for what it says.\n", window.Document.Text);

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
        var workspace = NewWorkspace(model: true, client: model);
        var window = workspace.NewWindow();
        await window.ChatPanel.UpdateModelAsync();
        await window.ChatPanel.Runner!.SendAsync("Hi");
        Assert.NotEmpty(window.ChatPanel.Runner.Conversation.Entries);

        await window.LoadFileAsync(_temp.File("other.md", "other"));

        Assert.Empty(window.ChatPanel.Runner!.Conversation.Entries);
        window.Close();
    }

    private Workspace NewWorkspace(bool model, IChatClient? client)
    {
        var workspace = new Workspace(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        if (model)
        {
            workspace.Settings.Models = [new ModelSettings { Name = "Test", BaseUrl = "http://localhost:1/v1", ModelName = "test" }];
        }
        if (client is not null)
        {
            workspace.CreateChatClient = (_, _) => client.AsBuilder().UseFunctionInvocation().Build();
        }
        return workspace;
    }
}
