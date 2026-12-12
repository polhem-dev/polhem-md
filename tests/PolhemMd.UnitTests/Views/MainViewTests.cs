using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PolhemMd.Credentials;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

/// <summary>The single-view UI's frame: its pages, and the dialogs it shows over them.</summary>
public sealed class MainViewTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "The single-view UI starts on Home, opens Settings from its bar, and goes back with the back button or Escape")]
    public async Task Pages()
    {
        var (window, main) = Show();
        Assert.Same(main.Home, main.Pages.CurrentPage);
        Assert.False(main.Pages.CanGoBack);

        Dialogs.Click(main.Home.SettingsButton);
        await SettledAsync(main);
        Assert.IsType<AppSettingsPage>(main.Pages.CurrentPage);
        var back = main.Pages.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_BackButton");
        Assert.Equal("Back", AutomationProperties.GetName(back));

        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        await SettledAsync(main);
        Assert.Same(main.Home, main.Pages.CurrentPage);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A message shows as a card over the page, answers with the button picked, and Escape picks the last")]
    public async Task Message()
    {
        var (window, main) = Show();
        var answer = main.ShowMessageAsync("Can't save", "The folder is read-only.", "Save As…", "OK");
        Dispatcher.UIThread.RunJobs();
        Assert.True(main.Overlay.IsShowing);
        Assert.Empty(window.OwnedWindows);
        Dialogs.Click(Dialogs.Button(main.Overlay, "Save As…"));
        Assert.Equal(0, await answer);
        Assert.False(main.Overlay.IsShowing);

        answer = main.ShowMessageAsync("Can't save", "The folder is read-only.", "Save As…", "OK");
        Dispatcher.UIThread.RunJobs();
        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Assert.Equal(1, await answer);
        Assert.False(main.Overlay.IsShowing);
        Assert.Same(main.Home, main.Pages.CurrentPage);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The name dialog shows over the page, refuses an empty name and returns the name typed")]
    public async Task Name()
    {
        var (window, main) = Show();
        var answer = main.AskNameAsync(nameof(Strings.Drive_NewFolderAtRoot), nameof(Strings.Drive_NewFolderHint), nameof(Strings.Action_Create), nameof(Strings.Drive_FolderNameEmpty));
        Dispatcher.UIThread.RunJobs();
        var input = Dialogs.All<TextBox>(main.Overlay).Single();
        var create = Dialogs.All<Button>(main.Overlay).Single(b => b.IsDefault);

        Dialogs.Click(create);
        Assert.True(main.Overlay.IsShowing);

        input.Text = "  Notes ";
        Dialogs.Click(create);
        Assert.Equal("Notes", await answer);
        Assert.False(main.Overlay.IsShowing);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Opening a web address from the + menu asks for it over Home and opens a page named after its file")]
    public async Task Address()
    {
        var (window, main) = Show();
        main.Home.OpenAddressItem.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Dialogs.All<TextBox>(main.Overlay).Single().Text = "https://example.com/docs/notes.md";
        Dialogs.Click(Dialogs.All<Button>(main.Overlay).Single(b => b.IsDefault));
        for (var i = 0; i < 400 && main.Pages.CurrentPage is not DocumentPage { View.IsBlank: false }; i++)
        {
            await SettledAsync(main);
        }

        var page = Assert.IsType<DocumentPage>(main.Pages.CurrentPage);
        Assert.Equal("notes.md", page.Title);
        Assert.False(main.Overlay.IsShowing);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "While the keyboard is up, a dialog is centred in the part of the screen above it, and goes back once it is down")]
    public async Task DialogAboveKeyboard()
    {
        var (window, main) = Show();
        var answer = main.AskNameAsync(nameof(Strings.Drive_NewFolderAtRoot), nameof(Strings.Drive_NewFolderHint), nameof(Strings.Action_Create), nameof(Strings.Drive_FolderNameEmpty));
        Dispatcher.UIThread.RunJobs();
        var card = Dialogs.All<TextBox>(main.Overlay).Single().GetVisualAncestors().OfType<Border>().Last(b => b.Parent is Border);
        var centred = card.TranslatePoint(new Point(0, card.Bounds.Height / 2), window)!.Value.Y;

        main.Overlay.OnKeyboard(new Rect(0, 544, 390, 300));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(300, main.Overlay.KeyboardInset);
        var bottom = card.TranslatePoint(new Point(0, card.Bounds.Height), window)!.Value.Y;
        Assert.True(bottom <= 544, $"The dialog ends at {bottom}, under the keyboard's top at 544.");

        main.Overlay.OnKeyboard(default);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(0, main.Overlay.KeyboardInset);
        Assert.Equal(centred, card.TranslatePoint(new Point(0, card.Bounds.Height / 2), window)!.Value.Y);

        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Assert.Null(await answer);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A dialog shown while the keyboard is up starts above it")]
    public void DialogShownWithKeyboardUp()
    {
        var (window, main) = Show();
        main.Overlay.OnKeyboard(new Rect(0, 544, 390, 300));
        _ = main.ShowMessageAsync("Can't save", "The folder is read-only.", "OK");
        Dispatcher.UIThread.RunJobs();

        var ok = Dialogs.Button(main.Overlay, "OK");
        Assert.True(ok.TranslatePoint(new Point(0, ok.Bounds.Height), window)!.Value.Y <= 544);
        window.Close();
    }

    private (Window Window, MainView Main) Show()
    {
        var appSession = new AppSession(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()))
        {
            // No test reaches the web: the one address read is answered here.
            Http = new FakeHttpHandler().Text("https://example.com/docs/notes.md", "# Notes\n", "text/markdown").Client(),
        };
        var main = new MainView(appSession);
        var window = new Window { Width = 390, Height = 844, Content = main };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, main);
    }

    internal static async Task SettledAsync(MainView main)
    {
        for (var i = 0; i < 400 && (main.Pages.IsNavigating || i < 2); i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(5);
        }
        Dispatcher.UIThread.RunJobs();
    }
}
