using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PolhemMd.Credentials;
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
        var workspace = new Workspace(new SettingsStore(path), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        var window = new SettingsWindow(workspace);
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var markAiText = window.GetVisualDescendants().OfType<CheckBox>().Single(c => (c.Content as string)?.StartsWith("Tint", StringComparison.Ordinal) == true);
        markAiText.IsChecked = false;

        Assert.False(workspace.Settings.MarkAiText);
        Assert.False(new SettingsStore(path).Load().MarkAiText);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Save and Cancel show only on the pages that keep drafts")]
    public void FooterOnDraftPages()
    {
        var workspace = new Workspace(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        var window = new SettingsWindow(workspace);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        bool SaveShown() => window.GetVisualDescendants().OfType<Button>().Any(b => b.Content as string == "Save" && b.IsEffectivelyVisible);

        Assert.Equal(0, window.SelectedPage);
        Assert.False(SaveShown());
        window.ShowModels();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, window.SelectedPage);
        Assert.True(SaveShown());
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The app icon loads from the app's resources")]
    public void AppIcon()
    {
        Assert.Equal(512, AppTheme.AppIcon.PixelSize.Width);
    }
}
