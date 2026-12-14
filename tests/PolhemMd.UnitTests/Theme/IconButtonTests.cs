using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PolhemMd.Credentials;
using PolhemMd.Settings;
using PolhemMd.Theme;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Theme;

public sealed class IconButtonTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "An icon button is named for screen readers and shows its name and keys, as the platform writes them, in a tooltip")]
    public void NameAndTooltip()
    {
        var button = new IconButton(AppIcons.Plus, "Add a model", new KeyGesture(Key.N, KeyModifiers.Control));

        Assert.Equal("Add a model", AutomationProperties.GetName(button));
        // The keys are written as the platform writes them, the same as in the welcome page and the settings.
        Assert.Equal($"Add a model ({PolhemMd.Views.Shortcuts.Display(new KeyGesture(Key.N, KeyModifiers.Control))})", ToolTip.GetTip(button));
        Assert.Equal("Add a model", ToolTip.GetTip(new IconToggleButton(AppIcons.Minus, "Add a model")));
    }

    [AvaloniaFact(DisplayName = "Every icon button in the settings has a name and a tooltip")]
    public void SettingsButtonsAreNamed()
    {
        var appSession = new AppSession(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        var window = new SettingsWindow(appSession);
        window.Show();
        var buttons = new List<Button>();
        for (var i = 0; i < window.Sheet.PageCount; i++)
        {
            window.Sheet.SelectPage((SettingsPage)i);
            Dispatcher.UIThread.RunJobs();
            buttons.AddRange(window.GetVisualDescendants().OfType<Button>().Where(b => b is IconButton));
        }

        Assert.NotEmpty(buttons);
        Assert.All(buttons, b =>
        {
            Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(b)));
            Assert.False(string.IsNullOrWhiteSpace(ToolTip.GetTip(b) as string));
        });
        window.Close();
    }

    [AvaloniaTheory(DisplayName = "The shared colors are defined for light and dark")]
    [InlineData("Light")]
    [InlineData("Dark")]
    public void ColorsForEachTheme(string variant)
    {
        var theme = variant == "Light" ? ThemeVariant.Light : ThemeVariant.Dark;
        foreach (var key in new[] { AppTheme.PanelBackground, AppTheme.SecondaryText, AppTheme.Divider, AppTheme.ErrorText })
        {
            Assert.True(Application.Current!.TryGetResource(key, theme, out var value), key);
            Assert.NotNull(value);
        }
    }

    [AvaloniaFact(DisplayName = "The app carries the license of the icons it uses")]
    public void CarriesIconLicense()
    {
        var notices = AboutWindow.Notices();

        Assert.Contains("Lucide", notices, StringComparison.Ordinal);
        Assert.Contains("ISC License", notices, StringComparison.Ordinal);
    }
}
