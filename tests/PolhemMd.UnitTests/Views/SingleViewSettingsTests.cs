using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PolhemMd.Credentials;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

/// <summary>The single-view UI's settings: the kinds in a list, each on its own page, kept as the desktop keeps them.</summary>
public sealed class SingleViewSettingsTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "The settings list the four kinds, and a general setting applies at once, with no Save on its page")]
    public async Task GeneralAppliesAtOnce()
    {
        var (window, main, appSession) = Show();
        var settings = await OpenSettingsAsync(main);
        Assert.Equal(
            ["General", "Models", "Commands", "Connections"],
            settings.Rows.Select(r => AutomationProperties.GetName(r)));

        var general = await OpenAsync(main, settings, SettingsPage.General);
        Assert.Null(general.SaveButton);
        var markAiText = general.GetVisualDescendants().OfType<CheckBox>()
            .Single(c => (c.Content as string)?.StartsWith("Show text written by AI", StringComparison.Ordinal) == true);
        markAiText.IsChecked = false;

        Assert.False(appSession.Settings.MarkAiText);
        Assert.False(new SettingsStore(Path.Combine(_temp.Path, "settings.json")).Load().MarkAiText);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A new command is kept with Save in the top bar, which goes back to the settings")]
    public async Task CommandSavedFromTheBar()
    {
        var (window, main, appSession) = Show();
        var settings = await OpenSettingsAsync(main);
        await settings.Editor.KeysLoaded;
        var commands = await OpenAsync(main, settings, SettingsPage.Commands);
        Assert.False(commands.SaveButton!.IsEnabled);

        Dialogs.Click(Find(commands, "Add a command"));
        Dispatcher.UIThread.RunJobs();
        Assert.True(commands.SaveButton.IsEnabled);
        Fill(commands, "Polish", "Polish it.");

        Dialogs.Click(commands.SaveButton);
        await MainViewTests.SettledAsync(main);

        Assert.Same(settings, main.Pages.CurrentPage);
        Assert.Equal("Polish", Assert.Single(appSession.Settings.Commands).Name);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Save on a command without an instruction says why on the page and keeps it")]
    public async Task IncompleteCommandSaysWhy()
    {
        var (window, main, appSession) = Show();
        var settings = await OpenSettingsAsync(main);
        await settings.Editor.KeysLoaded;
        var commands = await OpenAsync(main, settings, SettingsPage.Commands);

        Dialogs.Click(Find(commands, "Add a command"));
        Dispatcher.UIThread.RunJobs();
        Fill(commands, "Polish", string.Empty);
        Dialogs.Click(commands.SaveButton!);
        await MainViewTests.SettledAsync(main);

        Assert.Same(commands, main.Pages.CurrentPage);
        Assert.Contains("Polish", commands.Error, StringComparison.Ordinal);
        Assert.Empty(appSession.Settings.Commands);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "On a phone-wide page the model list sits above its form, not beside it")]
    public async Task NarrowModelsStack()
    {
        var (window, main, _) = Show();
        var settings = await OpenSettingsAsync(main);
        var models = await OpenAsync(main, settings, SettingsPage.Models);
        var list = models.GetVisualDescendants().OfType<ListBox>().First();
        var grid = models.GetVisualDescendants().OfType<Grid>()
            .First(g => g.Children.Count == 2 && g.Children[0].IsVisualAncestorOf(list));
        var (left, form) = (grid.Children[0], grid.Children[1]);

        Assert.True(form.Bounds.Top > left.Bounds.Bottom);
        Assert.Equal(left.Bounds.Width, form.Bounds.Width, 1);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A service on the Connections page opens as a page of its own, titled with the service and saying where to open things in this UI")]
    public async Task ConnectionOpensAsPage()
    {
        var (window, main, _) = Show();
        var settings = await OpenSettingsAsync(main);
        var connections = await OpenAsync(main, settings, SettingsPage.Connections);
        var list = settings.Editor.Connections;

        Dialogs.Click(list.RowOf(list.GitHub));
        await MainViewTests.SettledAsync(main);

        var page = Assert.IsType<ConnectionCardPage>(main.Pages.CurrentPage);
        Assert.Same(list.GitHub, page.Card);
        Assert.Equal("GitHub", Assert.IsType<TextBlock>(page.Header).Text);
        Assert.Null(list.Opened);
        // The card has no back button of its own: the top bar's is the only way back.
        Assert.DoesNotContain(page.GetVisualDescendants().OfType<Button>(), b => AutomationProperties.GetName(b) == Loc.T(nameof(Strings.Connections_Back)));
        var texts = page.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text).ToList();
        Assert.Contains(Loc.T(nameof(Strings.Connections_GitHubHintSingleView)), texts);
        Assert.DoesNotContain(Loc.T(nameof(Strings.Connections_GitHubHint)), texts);

        await main.Pages.PopAsync();
        await MainViewTests.SettledAsync(main);
        Assert.Same(connections, main.Pages.CurrentPage);

        Dialogs.Click(list.RowOf(list.Drive));
        await MainViewTests.SettledAsync(main);
        page = Assert.IsType<ConnectionCardPage>(main.Pages.CurrentPage);
        Assert.Same(list.Drive, page.Card);
        Assert.Contains(Loc.T(nameof(Strings.Connections_DriveHintSingleView)), page.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Asking for a service's connection opens its page, again after going back from it")]
    public async Task ShowConnectionOpensPage()
    {
        var (window, main, appSession) = Show();

        appSession.ShowConnection(main, ConnectionService.GitHub);
        await MainViewTests.SettledAsync(main);
        Assert.IsType<GitHubConnectionCard>(Assert.IsType<ConnectionCardPage>(main.Pages.CurrentPage).Card);

        await main.Pages.PopAsync();
        await MainViewTests.SettledAsync(main);
        var list = Assert.IsType<SettingsKindPage>(main.Pages.CurrentPage).GetVisualDescendants().OfType<ConnectionSettingsPage>().Single();
        Dialogs.Click(list.RowOf(list.GitHub));
        await MainViewTests.SettledAsync(main);
        Assert.True(Assert.IsType<ConnectionCardPage>(main.Pages.CurrentPage).Card.IsEffectivelyVisible);
        window.Close();
    }

    private (Window Window, MainView Main, AppSession AppSession) Show()
    {
        var appSession = new AppSession(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        var main = new MainView(appSession);
        var window = new Window { Width = 390, Height = 844, Content = main };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, main, appSession);
    }

    private static async Task<AppSettingsPage> OpenSettingsAsync(MainView main)
    {
        Dialogs.Click(main.Home.SettingsButton);
        await MainViewTests.SettledAsync(main);
        return Assert.IsType<AppSettingsPage>(main.Pages.CurrentPage);
    }

    private static async Task<SettingsKindPage> OpenAsync(MainView main, AppSettingsPage settings, SettingsPage kind)
    {
        Dialogs.Click(settings.Rows[(int)kind]);
        await MainViewTests.SettledAsync(main);
        var page = Assert.IsType<SettingsKindPage>(main.Pages.CurrentPage);
        Assert.Equal(kind, page.Kind);
        return page;
    }

    private static void Fill(Control page, string name, string prompt)
    {
        var form = page.GetVisualDescendants().OfType<CommandSettingsPage>().Single().GetVisualDescendants().OfType<TextBox>().ToList();
        form.First(t => !t.AcceptsReturn).Text = name;
        form.First(t => t.AcceptsReturn).Text = prompt;
        Dispatcher.UIThread.RunJobs();
    }

    private static Button Find(Control page, string name) =>
        page.GetVisualDescendants().OfType<Button>().First(b => AutomationProperties.GetName(b) == name);
}
