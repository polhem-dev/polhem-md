using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.GoogleDrive;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.UnitTests.GoogleDrive;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class DriveConnectionCardTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly FakeDrive _drive = new();
    private readonly FakeDriveSignIn _signIn = new();
    private SettingsWindow? _window;

    public void Dispose()
    {
        _window?.Close();
        _drive.Dispose();
        _temp.Dispose();
    }

    [AvaloniaFact(DisplayName = "Not connected, the Google Drive card offers to connect; connected in the browser, it names the account")]
    public async Task Connects()
    {
        _signIn.Authorize = (_, _) => Task.FromResult(FakeDriveSignIn.Authorized());
        _drive.Account("octo@example.com");
        var (_, card) = Open(new InMemoryCredentialStore());

        await card.ActivateAsync();
        Assert.True(card.ShowsConnect);

        await card.ConnectAsync();

        // The session's change notices bring the card up to date on the UI thread, a moment after the connection.
        await UntilAsync(() => card.ShowsConnected && card.Account == Loc.F(nameof(Strings.Drive_Connected), "octo@example.com"));
        Assert.Equal([DrivePick.None], _signIn.Picks);
    }

    [AvaloniaFact(DisplayName = "The card says it waits for the browser, and Cancel stops connecting without opening the browser again")]
    public async Task CancelsConnecting()
    {
        var (_, card) = Open(new InMemoryCredentialStore());

        var connecting = card.ConnectAsync();
        await UntilAsync(() => card.ShowsWaiting);
        Dialogs.Click(VisibleButton(card, Loc.T(nameof(Strings.Action_Cancel))));
        await connecting;

        Assert.True(card.ShowsConnect);
        Assert.Null(card.Error);
        Assert.Equal(1, _signIn.BrowserOpened);
    }

    [AvaloniaFact(DisplayName = "A connection that stopped working offers to reconnect, and opens no browser until Reconnect is clicked")]
    public async Task OffersReconnect()
    {
        var store = new InMemoryCredentialStore();
        store.Set(DriveApp.CredentialAccount, new DriveToken(string.Empty, null, null, null, "octo@example.com").Serialize());
        var (_, card) = Open(store);

        await card.ActivateAsync();

        Assert.True(card.ShowsReconnect);
        Assert.False(card.ShowsConnect);
        Assert.Equal(0, _signIn.BrowserOpened);
    }

    [AvaloniaFact(DisplayName = "Disconnect forgets the connection on this computer and offers the Google Account page")]
    public async Task Disconnects()
    {
        var store = FakeDrive.ConnectedStore();
        var (appSession, card) = Open(store);
        await card.ActivateAsync();
        Assert.True(card.ShowsConnected);

        Dialogs.Click(VisibleButton(card, Loc.T(nameof(Strings.Drive_Disconnect))));
        var message = await Dialogs.NextAsync(_window!);
        Assert.Contains(Dialogs.All<Button>(message), b => b.Content as string == Loc.T(nameof(Strings.Drive_OpenGoogleAccount)));
        await Dialogs.ClickAsync(_window!, message, Loc.T(nameof(Strings.Action_OK)));

        await UntilAsync(() => card.ShowsConnect);
        Assert.Equal(DriveConnection.NotConnected, await appSession.DriveSession.ConnectionAsync());
        Assert.Null(store.Get(DriveApp.CredentialAccount));
        Assert.Empty(_drive.Requests);
    }

    [AvaloniaFact(DisplayName = "A build without Google's client secret says Google Drive is not available, and cannot connect")]
    public async Task Unavailable()
    {
        var (appSession, card) = Open(new InMemoryCredentialStore(), signIn: false);

        await card.ActivateAsync();

        Assert.False(appSession.DriveSession.IsAvailable);
        Assert.False(VisibleButton(card, Loc.T(nameof(Strings.Drive_Connect))).IsEnabled);
    }

    [AvaloniaFact(DisplayName = "The Google Drive card links to the privacy policy")]
    public void LinksToPrivacyPolicy()
    {
        var (_, card) = Open(new InMemoryCredentialStore());

        Assert.Contains(Dialogs.All<HyperlinkButton>(card), b => b.IsEffectivelyVisible && b.Content as string == Loc.T(nameof(Strings.Drive_PrivacyPolicy)));
    }

    private (AppSession AppSession, DriveConnectionCard Card) Open(InMemoryCredentialStore store, bool signIn = true)
    {
        var credentials = Task.FromResult<ICredentialStore>(store);
        var appSession = new AppSession(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), credentials)
        {
            Http = new HttpClient(_drive, disposeHandler: false),
        };
        appSession.DriveSession = new DriveSession(credentials, signIn ? _signIn : null, TimeProvider.System);
        _window = new SettingsWindow(appSession);
        _window.Show();
        _window.Sheet.SelectPage(SettingsPage.Connections);
        _window.Sheet.Connections.Open(ConnectionService.GoogleDrive);
        Dispatcher.UIThread.RunJobs();
        return (appSession, _window.Sheet.Connections.Drive);
    }

    private static Button VisibleButton(Control root, string text) =>
        Dialogs.All<Button>(root).Single(b => b.IsEffectivelyVisible && b.Content as string == text);

    private static async Task UntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 400 && !condition(); i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
        Assert.True(condition());
    }
}
