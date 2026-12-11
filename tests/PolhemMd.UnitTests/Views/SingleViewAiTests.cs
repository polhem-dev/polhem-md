using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Microsoft.Extensions.AI;
using PolhemMd.AI;
using PolhemMd.Credentials;
using PolhemMd.Localization;
using PolhemMd.Settings;
using Avalonia.LogicalTree;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

/// <summary>The single-view UI's AI: the chat over or beside a document page, and the inline commands by touch.</summary>
public sealed class SingleViewAiTests : IDisposable
{
    private const string Text = "# Notes\n\nOne paragraph.\n";

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "On a phone the sparkles button opens the chat as a panel over the lower page, and its X closes it")]
    public async Task ChatAsSheet()
    {
        var model = new ScriptedChatClient(ScriptedChatClient.Text("Three points."));
        var (window, main, _) = Show(model);
        var page = await OpenAsync(main);
        Assert.Null(page.Chat);

        Dialogs.Click(page.ChatButton);

        Assert.True(page.ShowsChat);
        Assert.True(page.ShowsChatAsSheet);
        Assert.True(page.ChatButton.IsChecked);
        var chat = page.Chat!;
        await chat.UpdateModelAsync();
        await chat.Runner!.SendAsync("Sum it up");
        Assert.Contains(model.Requests[0], m => m.Text.Contains("One paragraph.", StringComparison.Ordinal));

        chat.GetLogicalDescendants().OfType<Button>().Single(b => Avalonia.Automation.AutomationProperties.GetName(b) == Loc.T(nameof(Strings.Action_Close)))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        Assert.False(page.ShowsChat);
        Assert.False(page.ShowsChatAsSheet);
        Assert.False(page.ChatButton.IsChecked);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "On a tablet the chat is a column at the right, and goes back to the panel when the screen narrows")]
    public async Task ChatAsColumn()
    {
        var (window, main, _) = Show();
        window.Width = 1024;
        Dispatcher.UIThread.RunJobs();
        var page = await OpenAsync(main);

        Dialogs.Click(page.ChatButton);
        Dispatcher.UIThread.RunJobs();

        Assert.False(page.ShowsChatAsSheet);
        // The column's border takes a pixel of its width.
        Assert.Equal(DocumentPage.ChatColumnWidth - 1, page.Chat!.Bounds.Width, 1);

        window.Width = 390;
        Dispatcher.UIThread.RunJobs();

        Assert.True(page.ShowsChatAsSheet);
        Assert.NotNull(TopLevel.GetTopLevel(page.Chat));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Dragging the panel's handle up makes the chat taller, within limits")]
    public async Task HandleResizes()
    {
        var (window, main, _) = Show();
        var page = await OpenAsync(main);
        Dialogs.Click(page.ChatButton);
        Dispatcher.UIThread.RunJobs();
        var before = page.SheetShare;
        var handle = page.SheetHandle;
        var start = handle.TranslatePoint(new Point(handle.Bounds.Width / 2, handle.Bounds.Height / 2), window)!.Value;

        window.MouseDown(start, MouseButton.Left);
        window.MouseMove(start - new Point(0, 150));
        window.MouseUp(start - new Point(0, 150), MouseButton.Left);
        Assert.True(page.SheetShare > before);

        Dispatcher.UIThread.RunJobs();
        start = handle.TranslatePoint(new Point(handle.Bounds.Width / 2, handle.Bounds.Height / 2), window)!.Value;
        window.MouseDown(start, MouseButton.Left);
        window.MouseMove(start + new Point(0, 2000));
        window.MouseUp(start + new Point(0, 2000), MouseButton.Left);
        Assert.Equal(0.25, page.SheetShare, 3);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "While the on-screen keyboard is open the chat panel takes most of the room left, and its own share after")]
    public async Task SheetAboveKeyboard()
    {
        var (window, main, _) = Show();
        var page = await OpenAsync(main);
        Dialogs.Click(page.ChatButton);
        Dispatcher.UIThread.RunJobs();
        var before = page.SheetHeight;

        page.OnKeyboardChanged(open: true);
        Assert.True(page.SheetHeight > before);

        page.OnKeyboardChanged(open: false);
        Assert.Equal(before, page.SheetHeight, 1);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Opened by touch, the chat leaves the prompt unfocused, so no keyboard covers the page; by mouse it focuses it")]
    public async Task FocusByPointer()
    {
        var (window, main, _) = Show();
        var page = await OpenAsync(main);
        var button = page.ChatButton;
        var point = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
        using (var touch = window.TouchBegin(point))
        {
            window.TouchEnd(touch, point);
        }
        Dispatcher.UIThread.RunJobs();
        Assert.True(page.ShowsChat);
        Assert.False(page.Chat!.IsKeyboardFocusWithin);

        Dialogs.Click(page.ChatButton);
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Assert.True(page.ShowsChat);
        Assert.True(page.Chat.IsKeyboardFocusWithin);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The chat follows the page's mode: it talks about the document in Read and proposes changes in Edit")]
    public async Task ChatFollowsMode()
    {
        var (window, main, _) = Show();
        var page = await OpenAsync(main);
        Dialogs.Click(page.ChatButton);
        Assert.Equal(Loc.T(nameof(Strings.Chat_EmptyReadingText)), page.Chat!.EmptyText);

        page.SetMode(DocumentMode.Edit);

        Assert.Equal(Loc.T(nameof(Strings.Chat_EmptyText)), page.Chat.EmptyText);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Edit with AI from the long-press menu opens the command card without key hints, and a tap runs a command")]
    public async Task EditWithAiByTouch()
    {
        var model = new ScriptedChatClient(ScriptedChatClient.Text("One better paragraph."));
        var (window, main, _) = Show(model);
        var page = await OpenAsync(main);
        page.SetMode(DocumentMode.Edit);
        var editor = page.View.Editor;
        editor.Select(Text.IndexOf("One", StringComparison.Ordinal), "One paragraph.".Length);
        var point = editor.TranslatePoint(new Point(40, 40), window)!.Value;
        using (var touch = window.TouchBegin(point))
        {
            window.TouchEnd(touch, point);
        }

        var item = editor.ContextMenu!.Items.OfType<MenuItem>().First();
        Assert.Equal(Loc.T(nameof(Strings.MenuItem_EditWithAi)), item.Header);
        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

        var inline = page.View.Inline;
        Assert.True(inline.IsOpen);
        Assert.False(inline.ShowsKeyHints);
        var list = inline.Layout.Card.GetLogicalDescendants().OfType<ListBox>().Single();
        list.SelectedIndex = 0;
        list.RaiseEvent(new TappedEventArgs(InputElement.TappedEvent, null!));
        for (var i = 0; i < 400 && inline.Result is null; i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }

        Assert.Equal("One better paragraph.", inline.Result);
        Assert.False(inline.ShowsKeyHints);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Edit with AI by mouse keeps the key hints")]
    public async Task EditWithAiByMouse()
    {
        var (window, main, _) = Show();
        var page = await OpenAsync(main);
        page.SetMode(DocumentMode.Edit);
        var editor = page.View.Editor;
        var point = editor.TranslatePoint(new Point(40, 40), window)!.Value;
        window.MouseDown(point, MouseButton.Right);
        window.MouseUp(point, MouseButton.Right);

        editor.ContextMenu!.Items.OfType<MenuItem>().First().RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

        Assert.True(page.View.Inline.IsOpen);
        Assert.True(page.View.Inline.ShowsKeyHints);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Settings asked for from the chat open on the single view's own pages, and the chat reconnects on coming back")]
    public async Task SettingsFromChat()
    {
        var (window, main, appSession) = Show();
        var page = await OpenAsync(main);
        Dialogs.Click(page.ChatButton);

        appSession.ShowSettings(main, SettingsPage.Models);
        for (var i = 0; i < 400 && (main.Pages.IsNavigating || main.Pages.CurrentPage is not SettingsKindPage); i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
        Assert.IsType<SettingsKindPage>(main.Pages.CurrentPage);

        await main.Pages.PopAsync();
        await MainViewTests.SettledAsync(main);
        await main.Pages.PopAsync();
        await MainViewTests.SettledAsync(main);

        Assert.Same(page, main.Pages.CurrentPage);
        await page.Chat!.Connecting;
        window.Close();
    }

    private async Task<DocumentPage> OpenAsync(MainView main)
    {
        var file = Path.Combine(_temp.Path, "notes.md");
        File.WriteAllText(file, Text);
        await main.OpenLocalFileAsync(file);
        for (var i = 0; i < 400; i++)
        {
            Dispatcher.UIThread.RunJobs();
            if (!main.Pages.IsNavigating && main.Pages.CurrentPage is DocumentPage { View.IsBlank: false } page)
            {
                return page;
            }
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
        throw new TimeoutException("No document was read.");
    }

    private (Window Window, MainView Main, AppSession AppSession) Show(IChatClient? client = null)
    {
        var appSession = new AppSession(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()))
        {
            // No test reaches the web.
            Http = new FakeHttpHandler().Client(),
        };
        appSession.Settings.Models = [new ModelSettings { Name = "Test", BaseUrl = "http://localhost:1/v1", ModelName = "test" }];
        var model = client ?? new ScriptedChatClient();
        appSession.CreateChatClient = (_, _) => model.AsBuilder().UseFunctionInvocation().Build();
        var main = new MainView(appSession);
        var window = new Window { Width = 390, Height = 844, Content = main };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, main, appSession);
    }
}
