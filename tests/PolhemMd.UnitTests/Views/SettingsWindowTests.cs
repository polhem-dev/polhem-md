using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PolhemMd.Credentials;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Theme;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class SettingsWindowTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "A general setting applies and is saved as soon as it changes, without Save")]
    public void GeneralAppliesAtOnce()
    {
        var path = Path.Combine(_temp.Path, "settings.json");
        var appSession = new AppSession(new SettingsStore(path), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        var window = new SettingsWindow(appSession);
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var markAiText = window.GetVisualDescendants().OfType<CheckBox>().Single(c => (c.Content as string)?.StartsWith("Show text written by AI", StringComparison.Ordinal) == true);
        markAiText.IsChecked = false;

        Assert.False(appSession.Settings.MarkAiText);
        Assert.False(new SettingsStore(path).Load().MarkAiText);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The General page shows the version running")]
    public void ShowsVersion()
    {
        var appSession = new AppSession(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        var window = new SettingsWindow(appSession);
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(PolhemMd.Updates.AppVersion.Text, window.Sheet.VersionText);
        Assert.NotEmpty(window.Sheet.VersionText!);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The General page links to the privacy policy under the version")]
    public void LinksPrivacyPolicy()
    {
        var appSession = new AppSession(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        var window = new SettingsWindow(appSession);
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Contains(Dialogs.All<HyperlinkButton>(window), b => b.IsEffectivelyVisible && b.Content as string == Loc.T(nameof(Strings.PrivacyPolicy)));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Save and Cancel show only on the pages that keep drafts")]
    public void FooterOnDraftPages()
    {
        var appSession = new AppSession(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        var window = new SettingsWindow(appSession);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        bool SaveShown() => window.GetVisualDescendants().OfType<Button>().Any(b => b.Content as string == "Save" && b.IsEffectivelyVisible);

        Assert.Equal(SettingsPage.General, window.Sheet.SelectedPage);
        Assert.False(SaveShown());
        window.Sheet.SelectPage(SettingsPage.Models);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(SettingsPage.Models, window.Sheet.SelectedPage);
        Assert.True(SaveShown());
        window.Sheet.SelectPage(SettingsPage.Connections);
        Dispatcher.UIThread.RunJobs();
        Assert.False(SaveShown());
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Save turns on only once a model or a command was changed")]
    public async Task SaveAfterEdit()
    {
        var appSession = new AppSession(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        appSession.Settings.Models.Add(new ModelSettings { Name = "Local", BaseUrl = "http://localhost:11434/v1", ModelName = "llama" });
        appSession.Settings.Commands.Add(new CustomCommand { Name = "Polish", Prompt = "Polish it." });
        var window = new SettingsWindow(appSession);
        window.Show();
        // Save also waits for the stored keys, which are read on the thread pool.
        await window.Sheet.KeysLoaded;
        Dispatcher.UIThread.RunJobs();
        Assert.False(window.Sheet.CanSave);
        window.Sheet.SelectPage(SettingsPage.Commands);
        Dispatcher.UIThread.RunJobs();
        Assert.False(window.Sheet.CanSave);

        var add = window.GetVisualDescendants().OfType<CommandSettingsPage>().Single()
            .GetVisualDescendants().OfType<Button>().First(b => Avalonia.Automation.AutomationProperties.GetName(b) == "Add a command");
        add.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.True(window.Sheet.CanSave);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The app icon loads from the app's resources")]
    public void AppIcon()
    {
        Assert.Equal(512, AppTheme.AppIcon.PixelSize.Width);
    }
}
