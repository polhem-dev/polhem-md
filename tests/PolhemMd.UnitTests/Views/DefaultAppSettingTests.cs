using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PolhemMd.Associations;
using PolhemMd.Credentials;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class DefaultAppSettingTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "Without a way to make the app the default, the General page leaves the setting out")]
    public void HiddenWithoutRegistration()
    {
        var window = Open(null);

        Assert.Null(window.MakeDefaultButton);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Make Default makes the app the default and says so, without the button")]
    public void MakesDefault()
    {
        var registration = new FakeRegistration(DefaultAppResult.Default);
        var window = Open(registration);
        Assert.False(window.IsDefaultApp);
        Assert.True(window.MakeDefaultButton!.IsEffectivelyVisible);

        Click(window.MakeDefaultButton);

        Assert.True(window.IsDefaultApp);
        Assert.False(window.MakeDefaultButton.IsEffectivelyVisible);
        Assert.Equal(1, registration.Made);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Where the system leaves the choice to the user, the page says where to make it")]
    public void ChooseInSystemSettings()
    {
        var window = Open(new FakeRegistration(DefaultAppResult.ChooseInSystemSettings));

        Click(window.MakeDefaultButton!);

        Assert.False(window.IsDefaultApp);
        Assert.True(Shown(window, "In the Windows Settings that opened"));
        Assert.False(Shown(window, "The system did not take the change"));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Where the system asks the user to confirm, the page says so, and not that it failed")]
    public void ConfirmInSystemDialog()
    {
        var window = Open(new FakeRegistration(DefaultAppResult.ConfirmInSystemDialog));

        Click(window.MakeDefaultButton!);

        Assert.False(window.IsDefaultApp);
        Assert.True(Shown(window, "macOS asks you to confirm"));
        Assert.False(Shown(window, "The system did not take the change"));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "When the system does not take the change, the page says what to do instead")]
    public void Failed()
    {
        var window = Open(new FakeRegistration(DefaultAppResult.Failed));

        Click(window.MakeDefaultButton!);

        Assert.False(window.IsDefaultApp);
        Assert.True(Shown(window, "The system did not take the change"));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The page reads the default again when its window comes back to the front")]
    public void ReadsAgainOnActivation()
    {
        var registration = new FakeRegistration(DefaultAppResult.ChooseInSystemSettings);
        var window = Open(registration);
        Click(window.MakeDefaultButton!);

        registration.Default = true;
        window.Activate();
        Dispatcher.UIThread.RunJobs();

        Assert.True(window.IsDefaultApp);
        Assert.False(Shown(window, "In the Windows Settings that opened"));
        window.Close();
    }

    private SettingsWindow Open(IDefaultAppRegistration? registration)
    {
        var appSession = new AppSession(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()))
        {
            DefaultApp = registration,
        };
        var window = new SettingsWindow(appSession);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static void Click(Button button)
    {
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    private static bool Shown(Window window, string start) =>
        window.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text?.StartsWith(start, StringComparison.Ordinal) == true && t.IsEffectivelyVisible);

    private sealed class FakeRegistration(DefaultAppResult result) : IDefaultAppRegistration
    {
        public bool Default { get; set; }

        public int Made { get; private set; }

        public Uri? SystemSettingsPage => null;

        public bool IsDefault() => Default;

        public DefaultAppResult MakeDefault()
        {
            Made++;
            Default = result == DefaultAppResult.Default;
            return result;
        }

        public void Refresh()
        {
            // Nothing to point again in a test.
        }
    }
}
