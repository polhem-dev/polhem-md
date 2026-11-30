using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class RemoteDocumentTests : IDisposable
{
    private const string Raw = "https://raw.githubusercontent.com/o/r/main/README.md";

    private const string Text =
        "# Project\n\n![logo](images/logo.png)\n\n![badge](https://user-images.githubusercontent.com/1/badge.png)\n\n" +
        "![pixel](https://tracker.test/pixel.gif)\n";

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "A GitHub file page opens its file read-only in Preview Only, without changing the view mode new windows take")]
    public async Task OpensReadOnly()
    {
        var (workspace, handler) = NewWorkspace();
        workspace.Settings.ViewMode = ViewMode.Split;
        var window = workspace.NewWindow();

        await workspace.OpenAddressAsync(new Uri("https://github.com/o/r/blob/main/README.md"), window);

        Assert.Equal(new Uri(Raw), Assert.Single(handler.Requests));
        Assert.Equal(new Uri(Raw), window.Document.Address);
        Assert.True(window.Document.IsReadOnly);
        Assert.True(window.Editor.IsReadOnly);
        Assert.Equal("README.md", window.Document.DisplayName);
        Assert.Equal(ViewMode.PreviewOnly, window.ViewMode);
        Assert.Equal(ViewMode.Split, workspace.Settings.ViewMode);
        Assert.False(window.Inline.Open());

        // The same document is brought forward rather than read again.
        await workspace.OpenAddressAsync(new Uri(Raw), null);
        Assert.Single(handler.Requests);
        Assert.Single(workspace.Windows);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Images from other sites wait for the bar's button, and those of the document's own site load at once")]
    public async Task HoldsBackOtherSites()
    {
        var (workspace, _) = NewWorkspace();
        var window = workspace.NewWindow();
        window.Show();
        // No image is fetched in tests; what matters is which are asked for.
        var asked = new List<Uri>();
        window.Viewer.ImageLoader = (uri, _) =>
        {
            lock (asked)
            {
                asked.Add(uri);
            }
            return Task.FromResult<Stream?>(null);
        };
        await window.LoadAddressAsync(new Uri(Raw));
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();

        Assert.NotNull(window.Viewer.ImageRequestFilter);
        Assert.Equal([new Uri("https://tracker.test/pixel.gif")], window.Viewer.HeldBackImages);
        Assert.True(window.ShowsImagesBar);
        lock (asked)
        {
            Assert.Contains(new Uri("https://raw.githubusercontent.com/o/r/main/images/logo.png"), asked);
            Assert.DoesNotContain(new Uri("https://tracker.test/pixel.gif"), asked);
        }

        window.LoadHeldBackImages();
        Dispatcher.UIThread.RunJobs();
        Assert.Empty(window.Viewer.HeldBackImages);
        Assert.False(window.ShowsImagesBar);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "With the setting on, images from other sites load without the bar")]
    public async Task LoadsWithSetting()
    {
        var (workspace, _) = NewWorkspace();
        workspace.Settings.LoadRemoteImages = true;
        var window = workspace.NewWindow();
        window.Show();
        window.Viewer.ImageLoader = (_, _) => Task.FromResult<Stream?>(null);

        await window.LoadAddressAsync(new Uri(Raw));
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(window.Viewer.HeldBackImages);
        Assert.False(window.ShowsImagesBar);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "An address that cannot be read leaves the window as it was")]
    public async Task Missing()
    {
        var (workspace, _) = NewWorkspace();
        var window = workspace.NewWindow();
        window.Show();

        var opening = window.LoadAddressAsync(new Uri("https://example.com/missing.md"));
        Dispatcher.UIThread.RunJobs();
        foreach (var dialog in workspace.Windows.SelectMany(w => w.OwnedWindows).ToList())
        {
            dialog.Close();
        }
        await opening;

        Assert.True(window.IsBlank);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The AI is not offered the tool that proposes edits for a document shown to read only")]
    public async Task NoEditsForReadOnly()
    {
        var (workspace, _) = NewWorkspace();
        var model = new ScriptedChatClient(ScriptedChatClient.Text("It is a README."));
        workspace.Settings.Models = [new ModelSettings { Name = "Test", BaseUrl = "http://localhost:1/v1", ModelName = "test" }];
        workspace.CreateChatClient = (_, _) => model;
        var window = workspace.NewWindow();
        window.Viewer.ImageLoader = (_, _) => Task.FromResult<Stream?>(null);
        await window.LoadAddressAsync(new Uri(Raw));
        await window.ChatPanel.UpdateModelAsync();

        await window.ChatPanel.Runner!.SendAsync("Shorten it");

        Assert.Contains(model.Requests[0], m => m.Text.Contains("# Project", StringComparison.Ordinal));
        Assert.DoesNotContain(model.Options[0]?.Tools ?? [], t => t.Name == PolhemMd.AI.AssistantInstructions.ProposeEditsToolName);
        window.Close();
    }

    [Fact(DisplayName = "Saved as a file, a web document becomes the user's own to change")]
    public void SaveAsFile()
    {
        var document = PolhemMd.Documents.MarkdownDocument.FromAddress(new Uri(Raw), "# Project\n");
        Assert.True(document.IsReadOnly);

        document.SaveAs(Path.Combine(_temp.Path, "README.md"));

        Assert.False(document.IsReadOnly);
        Assert.Null(document.Address);
        Assert.Equal("# Project\n", File.ReadAllText(Path.Combine(_temp.Path, "README.md")));
    }

    private (Workspace Workspace, FakeHttpHandler Handler) NewWorkspace()
    {
        var workspace = new Workspace(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        var handler = new FakeHttpHandler().Text(Raw, Text);
        workspace.Http = handler.Client();
        return (workspace, handler);
    }
}
