using System.Globalization;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

[Collection(nameof(PolhemMd.UnitTests.Localization.InterfaceLanguageTests))]
public sealed class SettingsLanguageTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose()
    {
        TestCulture.UseEnglish();
        _temp.Dispose();
    }

    [AvaloniaFact(DisplayName = "A language picked in Settings is shown only once the app has got ready for it, such as the web app's font")]
    public async Task LanguageWaitsForItsFont()
    {
        var ready = new TaskCompletionSource();
        CultureInfo? prepared = null;
        var appSession = new AppSession(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()))
        {
            PrepareLanguageAsync = culture =>
            {
                prepared = culture;
                return ready.Task;
            },
        };
        var editor = new SettingsEditor(appSession, []);
        var language = editor.Page(SettingsPage.General).GetLogicalDescendants().OfType<ComboBox>().First();

        language.SelectedIndex = IndexOf("zh-CN");
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("zh-CN", prepared?.Name);
        Assert.Equal("en-US", Loc.Culture.Name);
        Assert.Equal("zh-CN", appSession.Settings.Language);
        ready.SetResult();
        await Task.Yield();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("zh-CN", Loc.Culture.Name);
    }

    [AvaloniaFact(DisplayName = "A language picked while another got ready wins over it")]
    public void LaterLanguageWins()
    {
        var waits = new Dictionary<string, TaskCompletionSource>();
        var appSession = new AppSession(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()))
        {
            PrepareLanguageAsync = culture => (waits[culture.Name] = new TaskCompletionSource()).Task,
        };
        var editor = new SettingsEditor(appSession, []);
        var language = editor.Page(SettingsPage.General).GetLogicalDescendants().OfType<ComboBox>().First();

        language.SelectedIndex = IndexOf("zh-CN");
        language.SelectedIndex = IndexOf("ja-JP");
        waits["ja-JP"].SetResult();
        Dispatcher.UIThread.RunJobs();
        waits["zh-CN"].SetResult();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("ja-JP", Loc.Culture.Name);
    }

    // The list starts with the system's language, then Loc.Languages in order.
    private static int IndexOf(string culture) => Loc.Languages.ToList().FindIndex(l => l.Culture == culture) + 1;
}
