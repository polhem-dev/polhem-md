using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.Settings;

namespace PolhemMd.UnitTests;

public sealed class AppSessionCredentialTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "A key is read off the UI thread, so a keychain that waits for the user holds back no window")]
    public async Task KeyOffUiThread()
    {
        using var store = new WaitingCredentialStore();
        var appSession = new AppSession(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(store));
        var model = new ModelSettings { Name = "Test", BaseUrl = "http://localhost:1/v1", ModelName = "test" };

        var connecting = appSession.ConnectAsync(model);
        for (var i = 0; i < 50 && !store.Asked.IsSet; i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(10);
        }

        Assert.True(store.Asked.IsSet);
        Assert.False(store.AskedOnUiThread);
        Assert.False(connecting.IsCompleted);
        store.Answer.Set();
        using var client = await connecting;
        Assert.NotNull(client);
    }

    [AvaloniaFact(DisplayName = "When a slow key read finishes after a later one, the chat keeps the later model")]
    public async Task LatestConnectionWins()
    {
        using var store = new WaitingCredentialStore { Waits = false };
        var appSession = new AppSession(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(store));
        var first = new ModelSettings { Name = "First", BaseUrl = "http://localhost:1/v1", ModelName = "a" };
        var second = new ModelSettings { Name = "Second", BaseUrl = "http://localhost:2/v1", ModelName = "b" };
        appSession.Settings.Models = [first, second];
        appSession.Settings.DefaultModelId = first.Id;
        var firstClient = new ScriptedChatClient();
        var secondClient = new ScriptedChatClient();
        appSession.CreateChatClient = (model, _) => model.Id == first.Id ? firstClient : secondClient;
        var window = appSession.NewWindow();
        await window.Workbench.ChatPanel.Connecting;

        store.Waits = true;
        var slow = window.Workbench.ChatPanel.UpdateModelAsync();
        for (var i = 0; i < 50 && !store.Asked.IsSet; i++)
        {
            await Task.Delay(10);
        }
        store.Waits = false;
        appSession.Settings.DefaultModelId = second.Id;
        await window.Workbench.ChatPanel.UpdateModelAsync();
        store.Answer.Set();
        await slow;

        Assert.Equal(second.Id, window.Workbench.ChatPanel.ModelId);
        Assert.Same(secondClient, window.Workbench.ChatPanel.Runner!.Client);
        window.Close();
    }

    /// <summary>A store whose reads wait, as the macOS Keychain does while it asks the user.</summary>
    private sealed class WaitingCredentialStore : ICredentialStore, IDisposable
    {
        public ManualResetEventSlim Asked { get; } = new();

        public ManualResetEventSlim Answer { get; } = new();

        public bool AskedOnUiThread { get; private set; }

        /// <summary>Whether a read waits for <see cref="Answer"/>; set before the read starts.</summary>
        public volatile bool Waits = true;

        public string Description => "a store that waits";

        public bool IsPersistent => true;

        public string? Get(string account)
        {
            if (!Waits)
            {
                return "key";
            }
            AskedOnUiThread = Dispatcher.UIThread.CheckAccess();
            Asked.Set();
            Answer.Wait(TimeSpan.FromSeconds(10));
            return "key";
        }

        public void Set(string account, string secret)
        {
        }

        public void Remove(string account)
        {
        }

        public void Dispose()
        {
            Asked.Dispose();
            Answer.Dispose();
        }
    }
}
