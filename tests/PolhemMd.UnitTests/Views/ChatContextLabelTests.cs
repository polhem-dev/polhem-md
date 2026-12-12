using System.Globalization;
using Avalonia.Headless.XUnit;
using Microsoft.Extensions.AI;
using PolhemMd.AI;
using PolhemMd.Credentials;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

[Collection(nameof(PolhemMd.UnitTests.Localization.InterfaceLanguageTests))]
public sealed class ChatContextLabelTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "The label on a prompt's document is in the interface language, and still counts after the language changes")]
    public async Task LabelFollowsLanguage()
    {
        var path = _temp.File("doc.md", "Some text.\n");
        var model = new ScriptedChatClient(ScriptedChatClient.Text("One."), ScriptedChatClient.Text("Two."));
        var appSession = new AppSession(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        appSession.Settings.Models = [new ModelSettings { Name = "Test", BaseUrl = "http://localhost:1/v1", ModelName = "test" }];
        // Edits are proposed only in Edit.
        appSession.Settings.Mode = DocumentMode.Edit;
        appSession.CreateChatClient = (_, _) => model.AsBuilder().UseFunctionInvocation().Build();
        var window = appSession.NewWindow();
        await window.Workbench.ActiveDocument.LoadFileAsync(path);
        await window.Workbench.ChatPanel.UpdateModelAsync();
        static bool OffersEdits(ChatOptions? options) =>
            options?.Tools?.Any(t => t.Name == AssistantInstructions.ProposeEditsToolName) == true;
        try
        {
            Loc.SetCulture(CultureInfo.GetCultureInfo("zh-TW"));
            window.Workbench.ChatPanel.ContextChoice.SelectedIndex = 1;
            await window.Workbench.ChatPanel.Runner!.SendAsync("Shorten it");
            Loc.SetCulture(CultureInfo.GetCultureInfo("en-US"));
            window.Workbench.ChatPanel.ContextChoice.SelectedIndex = 2;
            await window.Workbench.ChatPanel.Runner.SendAsync("Once more");
        }
        finally
        {
            Loc.SetCulture(CultureInfo.GetCultureInfo("en-US"));
        }

        Assert.Contains("文件：doc.md", string.Join("\n", model.Requests[0].Select(m => m.Text)), StringComparison.Ordinal);
        Assert.True(OffersEdits(model.Options[0]));
        Assert.True(OffersEdits(model.Options[1]));
        window.Close();
    }

    [Theory(DisplayName = "The selection and the document are recognized by their label in any language, and a reference is not")]
    [InlineData("Selection", true)]
    [InlineData("選択範囲", true)]
    [InlineData("Document: notes.md", true)]
    [InlineData("文档：笔记.md", true)]
    [InlineData("Reference: other.md", false)]
    [InlineData("參考：other.md", false)]
    public void RecognizesLabels(string label, bool isDocument) =>
        Assert.Equal(isDocument, ChatPanel.IsDocumentContext(label));
}
