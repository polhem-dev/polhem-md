using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Microsoft.Extensions.AI;
using PolhemMd.Credentials;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class InlineAssistTests : IDisposable
{
    private const string Text = "# Notes\n\nThis paragraph is rather long.\n\nThe end.\n";

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "A command on the paragraph at the caret shows the model's text and changes the document only on accept, in one undo step")]
    public async Task RunAndAccept()
    {
        var model = new ScriptedChatClient(ScriptedChatClient.Text("This is short."));
        var (window, _) = await OpenAsync(model);
        window.Workbench.ActiveDocument.Editor.CaretOffset = 15;

        Assert.True(window.Workbench.ActiveDocument.Inline.Open());
        await window.Workbench.ActiveDocument.Inline.RunAsync("Shorten it", null);

        Assert.Equal("This is short.", window.Workbench.ActiveDocument.Inline.Result);
        Assert.Equal(Text, window.Workbench.ActiveDocument.Editor.Markdown);
        Assert.Contains("This paragraph is rather long.", model.Requests[0][1].Text, StringComparison.Ordinal);

        window.Workbench.ActiveDocument.Inline.Accept();
        Assert.False(window.Workbench.ActiveDocument.Inline.IsOpen);
        Assert.Equal("# Notes\n\nThis is short.\n\nThe end.\n", window.Workbench.ActiveDocument.Editor.Markdown);
        Assert.True(window.Workbench.ActiveDocument.Editor.Undo());
        Assert.Equal(Text, window.Workbench.ActiveDocument.Editor.Markdown);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A command with a model of its own runs on that model")]
    public async Task CommandModel()
    {
        var (window, appSession) = await OpenAsync(new ScriptedChatClient(ScriptedChatClient.Text("x")));
        var second = new ModelSettings { Name = "Second", BaseUrl = "http://localhost:2/v1", ModelName = "b" };
        appSession.Settings.Models.Add(second);
        var used = new List<string>();
        var create = appSession.CreateChatClient;
        appSession.CreateChatClient = (model, key) =>
        {
            used.Add(model.Name);
            return create(model, key);
        };
        window.Workbench.ActiveDocument.Editor.Select(0, 7);

        window.Workbench.ActiveDocument.Inline.Open();
        await window.Workbench.ActiveDocument.Inline.RunAsync("Polish", second.Id);
        window.Workbench.ActiveDocument.Inline.Close();
        window.Workbench.ActiveDocument.Inline.Open();
        await window.Workbench.ActiveDocument.Inline.RunAsync("Polish", null);

        Assert.Equal(["Second", "Test"], used);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Typing in the passage while the model answers means its text can no longer be accepted")]
    public async Task ChangedPassage()
    {
        var (window, _) = await OpenAsync(new ScriptedChatClient(ScriptedChatClient.Text("New.")));
        window.Workbench.ActiveDocument.Editor.Select(9, 30);
        window.Workbench.ActiveDocument.Inline.Open();
        await window.Workbench.ActiveDocument.Inline.RunAsync("Shorten it", null);

        window.Workbench.ActiveDocument.Editor.Replace(14, 9, "sentence");
        Dispatcher.UIThread.RunJobs();
        window.Workbench.ActiveDocument.Inline.Accept();

        Assert.Equal("# Notes\n\nThis sentence is rather long.\n\nThe end.\n", window.Workbench.ActiveDocument.Editor.Markdown);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Closing the card leaves the document and drops the marks")]
    public async Task Close()
    {
        var (window, _) = await OpenAsync(new ScriptedChatClient(ScriptedChatClient.Text("New.")));
        window.Workbench.ActiveDocument.Editor.Select(9, 30);
        window.Workbench.ActiveDocument.Inline.Open();
        await window.Workbench.ActiveDocument.Inline.RunAsync("Shorten it", null);

        window.Workbench.ActiveDocument.Inline.Close();

        Assert.Equal(Text, window.Workbench.ActiveDocument.Editor.Markdown);
        Assert.Empty(window.Workbench.ActiveDocument.Editor.Marks);
        Assert.Null(window.Workbench.ActiveDocument.Inline.Result);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "On a blank line the card says how to choose text, and typing closes it")]
    public async Task NothingToEdit()
    {
        var model = new ScriptedChatClient(ScriptedChatClient.Text("x"));
        var (window, _) = await OpenAsync(model);
        window.Workbench.ActiveDocument.Editor.CaretOffset = 8;

        Assert.False(window.Workbench.ActiveDocument.Inline.Open());
        Assert.True(window.Workbench.ActiveDocument.Inline.IsOpen);
        Assert.Empty(window.Workbench.ActiveDocument.Editor.Marks);

        window.Workbench.ActiveDocument.Editor.Replace(8, 0, "Hi");
        Assert.False(window.Workbench.ActiveDocument.Inline.IsOpen);
        Assert.Empty(model.Requests);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "In a narrow editor the card narrows to stay inside it, so its input shows what is typed")]
    public async Task NarrowEditor()
    {
        var (window, _) = await OpenAsync(new ScriptedChatClient(ScriptedChatClient.Text("x")));
        window.Width = 560;
        window.Workbench.ActiveDocument.Editor.CaretOffset = 15;

        window.Workbench.ActiveDocument.Inline.Open();
        window.Workbench.ActiveDocument.Inline.Input.Text = "news";
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        var (card, overlay) = window.Workbench.ActiveDocument.Inline.Layout;
        Assert.True(overlay.Bounds.Width < 340, $"the editor is {overlay.Bounds.Width} wide");
        var left = Avalonia.Controls.Canvas.GetLeft(card);
        Assert.True(left >= 0 && left + card.Bounds.Width <= overlay.Bounds.Width, $"card {left}+{card.Bounds.Width} in {overlay.Bounds.Width}");
        Assert.True(window.Workbench.ActiveDocument.Inline.Input.Bounds.Width <= card.Bounds.Width);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "On text at the bottom of the editor the card goes above it, so it never covers the text it works on")]
    public async Task CardKeepsOffTheText()
    {
        var (window, _) = await OpenAsync(new ScriptedChatClient(ScriptedChatClient.Text("A shorter line.")));
        window.Height = 420;
        window.Workbench.ActiveDocument.Editor.Markdown = string.Concat(Enumerable.Range(1, 80).Select(i => $"Line {i} of the document.\n\n"));
        window.Workbench.ActiveDocument.Editor.ScrollToSourceOffset(0);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        var (card, overlay) = window.Workbench.ActiveDocument.Inline.Layout;

        // The last line that shows whole, at the bottom of the editor.
        var text = window.Workbench.ActiveDocument.Editor.Markdown!;
        var start = Enumerable.Range(1, 80).Select(i => text.IndexOf($"Line {i} of", StringComparison.Ordinal))
            .Where(o => window.Workbench.ActiveDocument.Editor.GetTextBounds(o, 5) is { } b && window.Workbench.ActiveDocument.Editor.TranslatePoint(b.BottomLeft, overlay) is { } p && p.Y <= overlay.Bounds.Height)
            .Last();
        window.Workbench.ActiveDocument.Editor.Select(start, "Line 10 of the document.".Length);
        window.Workbench.ActiveDocument.Inline.Open();
        await window.Workbench.ActiveDocument.Inline.RunAsync("Shorten it", null);
        for (var i = 0; i < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }

        var bounds = window.Workbench.ActiveDocument.Editor.GetTextBounds(start, 5)!.Value;
        var top = window.Workbench.ActiveDocument.Editor.TranslatePoint(bounds.TopLeft, overlay)!.Value.Y;
        var bottom = window.Workbench.ActiveDocument.Editor.TranslatePoint(bounds.BottomLeft, overlay)!.Value.Y;
        var cardTop = Avalonia.Controls.Canvas.GetTop(card);
        var cardBottom = cardTop + card.Bounds.Height;
        Assert.True(cardBottom <= top || cardTop >= bottom, $"card {cardTop}..{cardBottom} over the text {top}..{bottom}");
        Assert.True(cardBottom <= overlay.Bounds.Height, $"card ends at {cardBottom} in {overlay.Bounds.Height}");
        window.Close();
    }

    [AvaloniaFact(DisplayName = "When the card fits neither below nor above the text, the editor scrolls the text to its top")]
    public async Task CardScrollsTheText()
    {
        var (window, _) = await OpenAsync(new ScriptedChatClient(ScriptedChatClient.Text("A shorter line."), ScriptedChatClient.Text("A shorter line.")));
        window.Height = 200;
        window.Workbench.ActiveDocument.Editor.Markdown = string.Concat(Enumerable.Range(1, 80).Select(i => $"Line {i} of the document.\n\n"));
        window.Workbench.ActiveDocument.Editor.ScrollToSourceOffset(0);
        Settle(window);
        var (card, overlay) = window.Workbench.ActiveDocument.Inline.Layout;
        var text = window.Workbench.ActiveDocument.Editor.Markdown!;

        // The card's height with an answer in it, from a first run on the first line.
        window.Workbench.ActiveDocument.Editor.Select(0, 5);
        window.Workbench.ActiveDocument.Inline.Open();
        await window.Workbench.ActiveDocument.Inline.RunAsync("Shorten it", null);
        Settle(window);
        var height = card.Bounds.Height;
        window.Workbench.ActiveDocument.Inline.Close();
        window.Workbench.ActiveDocument.Editor.ScrollToSourceOffset(0);
        Settle(window);

        // A line in view with no room for the card below it, nor above it.
        var start = Enumerable.Range(1, 80).Select(i => text.IndexOf($"Line {i} of", StringComparison.Ordinal))
            .First(o => window.Workbench.ActiveDocument.Editor.GetTextBounds(o, 5) is { } b
                && window.Workbench.ActiveDocument.Editor.TranslatePoint(b.TopLeft, overlay) is { } top
                && window.Workbench.ActiveDocument.Editor.TranslatePoint(b.BottomLeft, overlay) is { } bottom
                && top.Y > 8 && bottom.Y + 4 + height > overlay.Bounds.Height - 8 && top.Y - height - 4 < 4);
        window.Workbench.ActiveDocument.Editor.Select(start, 5);
        window.Workbench.ActiveDocument.Inline.Open();
        await window.Workbench.ActiveDocument.Inline.RunAsync("Shorten it", null);
        Settle(window);

        Assert.Equal(start, window.Workbench.ActiveDocument.Editor.FirstVisibleSourceOffset);
        window.Close();
    }

    private static void Settle(Avalonia.Controls.Window window)
    {
        for (var i = 0; i < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    [AvaloniaFact(DisplayName = "The command list offers the built-in commands and the user's own, filtered by what is typed")]
    public async Task CommandList()
    {
        var (window, appSession) = await OpenAsync(new ScriptedChatClient(ScriptedChatClient.Text("x")));
        appSession.Settings.Commands = [new CustomCommand { Name = "Newsletter", Prompt = "Rewrite for a newsletter." }];
        window.Workbench.ActiveDocument.Editor.CaretOffset = 15;

        window.Workbench.ActiveDocument.Inline.Open();
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.Workbench.ActiveDocument.Inline.Input.IsFocused);
        Assert.Contains(window.Workbench.ActiveDocument.Inline.CommandMatches(), c => c.Name == "Polish");
        Assert.Contains(window.Workbench.ActiveDocument.Inline.CommandMatches(), c => c.Name == "Newsletter");

        window.Workbench.ActiveDocument.Inline.Input.Text = "news";
        Assert.Equal("Newsletter", Assert.Single(window.Workbench.ActiveDocument.Inline.CommandMatches()).Name);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Without a model the card says to connect one and the document stays as it was")]
    public async Task NoModel()
    {
        var appSession = new AppSession(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        var window = appSession.NewWindow();
        await window.Workbench.ActiveDocument.LoadFileAsync(_temp.File("doc.md", Text));
        window.Workbench.ActiveDocument.Editor.CaretOffset = 15;

        window.Workbench.ActiveDocument.Inline.Open();
        await window.Workbench.ActiveDocument.Inline.RunAsync("Shorten it", null);

        Assert.True(window.Workbench.ActiveDocument.Inline.IsOpen);
        Assert.Null(window.Workbench.ActiveDocument.Inline.Result);
        Assert.Equal(Text, window.Workbench.ActiveDocument.Editor.Markdown);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "When the model fails the card says why, and Try again asks it once more with the same instruction")]
    public async Task FailsThenRetries()
    {
        var model = new FailingOnceChatClient(new HttpRequestException("The server is not reachable."), "This is short.");
        var (window, _) = await OpenAsync(model);
        var inline = window.Workbench.ActiveDocument.Inline;
        window.Workbench.ActiveDocument.Editor.CaretOffset = 15;

        inline.Open();
        await inline.RunAsync("Shorten it", null);
        Assert.Null(inline.Result);
        Assert.Contains(CardTexts(inline), t => t == "The server is not reachable.");

        Dialogs.Click(CardButton(inline, nameof(Strings.Action_TryAgain)));
        await inline.Running!;

        Assert.Equal(["Shorten it", "Shorten it"], model.Instructions);
        Assert.Equal("This is short.", inline.Result);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A model that answers with no text gets the card saying so, and Close leaves the document as it was")]
    public async Task EmptyAnswer()
    {
        var (window, _) = await OpenAsync(new ScriptedChatClient(ScriptedChatClient.Text("  \n")));
        var inline = window.Workbench.ActiveDocument.Inline;
        window.Workbench.ActiveDocument.Editor.CaretOffset = 15;

        inline.Open();
        await inline.RunAsync("Shorten it", null);
        Assert.Contains(CardTexts(inline), t => t == Loc.T(nameof(Strings.Inline_NoText)));
        Dialogs.Click(CardButton(inline, nameof(Strings.Action_Close)));

        Assert.False(inline.IsOpen);
        Assert.Equal(Text, window.Workbench.ActiveDocument.Editor.Markdown);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "In the card's input, Down and Up choose a command or none, and Enter runs the command chosen or else what was typed")]
    public async Task InputKeys()
    {
        var model = new ScriptedChatClient(ScriptedChatClient.Text("x"), ScriptedChatClient.Text("y"));
        var (window, appSession) = await OpenAsync(model);
        appSession.Settings.Commands = [new CustomCommand { Name = "Pirate", Prompt = "Talk like a pirate." }];
        var inline = window.Workbench.ActiveDocument.Inline;
        window.Workbench.ActiveDocument.Editor.CaretOffset = 15;

        inline.Open();
        inline.Input.Text = "pirate";
        Press(inline.Input, Key.Up);
        Press(inline.Input, Key.Down);
        Press(inline.Input, Key.Enter);
        await inline.Running!;
        Assert.Contains("Talk like a pirate.", model.Requests[0][1].Text, StringComparison.Ordinal);

        inline.Open();
        inline.Input.Text = "Make it rhyme";
        Press(inline.Input, Key.Up);
        Press(inline.Input, Key.Enter);
        await inline.Running!;
        Assert.Contains("Make it rhyme", model.Requests[1][1].Text, StringComparison.Ordinal);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "With the model's text shown, Enter in the card accepts it, and Escape closes the card without it")]
    public async Task CardKeys()
    {
        var (window, _) = await OpenAsync(new ScriptedChatClient(ScriptedChatClient.Text("This is short.")));
        var inline = window.Workbench.ActiveDocument.Inline;
        var editor = window.Workbench.ActiveDocument.Editor;

        editor.CaretOffset = 15;
        inline.Open();
        await inline.RunAsync("Shorten it", null);
        Press(inline.Layout.Card, Key.Escape);
        Assert.False(inline.IsOpen);
        Assert.Equal(Text, editor.Markdown);

        editor.CaretOffset = 15;
        inline.Open();
        await inline.RunAsync("Shorten it", null);
        Press(inline.Layout.Card, Key.Enter);
        Assert.Equal("# Notes\n\nThis is short.\n\nThe end.\n", editor.Markdown);
        window.Close();
    }

    private static Button CardButton(InlineAssist inline, string name) =>
        inline.Layout.Card.GetLogicalDescendants().OfType<Button>().Single(b => ToolTip.GetTip(b) as string == Loc.T(name));

    private static IEnumerable<string?> CardTexts(InlineAssist inline) =>
        inline.Layout.Card.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text);

    private static void Press(Control target, Key key) =>
        target.RaiseEvent(new KeyEventArgs { Key = key, RoutedEvent = InputElement.KeyDownEvent });

    /// <summary>A model that fails its first request, and answers every later one with the same text.</summary>
    private sealed class FailingOnceChatClient(Exception failure, string text) : IChatClient
    {
        public List<string> Instructions { get; } = [];

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            GetStreamingResponseAsync(messages, options, cancellationToken).ToChatResponseAsync(cancellationToken);

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var request = messages.ToList();
            Instructions.Add(request[^1].Text.Contains("Shorten it", StringComparison.Ordinal) ? "Shorten it" : request[^1].Text);
            await Task.Yield();
            if (Instructions.Count == 1)
            {
                throw failure;
            }
            yield return new ChatResponseUpdate(ChatRole.Assistant, text);
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }

    private async Task<(DocumentWindow Window, AppSession AppSession)> OpenAsync(IChatClient client)
    {
        var appSession = new AppSession(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        appSession.Settings.Models = [new ModelSettings { Name = "Test", BaseUrl = "http://localhost:1/v1", ModelName = "test" }];
        appSession.CreateChatClient = (_, _) => client;
        // The editor shows beside the preview, as it must for a rewrite.
        appSession.Settings.Mode = DocumentMode.Edit;
        var window = appSession.NewWindow();
        await window.Workbench.ActiveDocument.LoadFileAsync(_temp.File("doc.md", Text));
        // The chat panel connects its model as the window opens; that finishes before a test replaces the client.
        await window.Workbench.ChatPanel.Connecting;
        return (window, appSession);
    }
}
