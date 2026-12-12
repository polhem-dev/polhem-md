using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PolhemMd.GoogleDrive;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The Connections page's Google Drive card: Connect, the account connected with Disconnect, or Reconnect once the
/// connection stopped working. Only these buttons open the browser; the app never does by itself.
/// </summary>
internal sealed class DriveConnectionCard : ConnectionCard
{
    private readonly AppSessionBase _appSession;
    private readonly Button _connect;
    private readonly Control _waiting;
    private readonly Control _connected;
    private readonly TextBlock _account;
    private readonly Control _reconnect;
    private readonly TextBlock _error;
    private readonly TextBlock _unavailable;
    private DriveConnection? _connection;
    private string? _accountName;
    private bool _isAuthorizing;
    private int _activation;

    /// <param name="appSession">The session whose Google Drive connection the card shows.</param>
    /// <param name="singleView">Whether the card is in the single-view UI, which has no menu bar.</param>
    public DriveConnectionCard(AppSessionBase appSession, bool singleView = false)
    {
        _appSession = appSession;

        _connect = LocBindings.Bind(new Button { HorizontalAlignment = HorizontalAlignment.Left }, ContentProperty, nameof(Strings.Drive_Connect));
        _connect.Classes.Add("accent");
        _connect.Click += (_, _) => _ = ConnectAsync();

        var cancel = LocBindings.Bind(new Button(), ContentProperty, nameof(Strings.Action_Cancel));
        cancel.Click += (_, _) => _appSession.DriveSession.CancelAuthorization();
        _waiting = new StackPanel
        {
            Spacing = AppTheme.Space2,
            IsVisible = false,
            Children =
            {
                LocBindings.Bind(AppTheme.Secondary(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap }), TextBlock.TextProperty, nameof(Strings.Drive_WaitingForBrowser)),
                cancel,
            },
        };

        _account = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        _connected = Section(AccountRow(Checked(), _account));
        _connected.IsVisible = false;

        var reconnect = LocBindings.Bind(new Button { VerticalAlignment = VerticalAlignment.Center }, ContentProperty, nameof(Strings.Drive_Reconnect));
        reconnect.Classes.Add("accent");
        reconnect.Click += (_, _) => _ = ConnectAsync();
        _reconnect = new StackPanel
        {
            Spacing = AppTheme.Space2,
            IsVisible = false,
            Children =
            {
                LocBindings.Bind(new TextBlock { TextWrapping = TextWrapping.Wrap }, TextBlock.TextProperty, nameof(Strings.Drive_ReconnectNeeded)),
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = AppTheme.Space2, Children = { reconnect, DisconnectButton() } },
            },
        };

        _error = AppTheme.Bind(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, IsVisible = false }, TextBlock.ForegroundProperty, AppTheme.ErrorText);
        _unavailable = LocBindings.Bind(AppTheme.Secondary(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, IsVisible = false }), TextBlock.TextProperty, nameof(Strings.Drive_Unavailable));

        // The address is taken when clicked, so the page is in the language the interface has then.
        var privacy = LocBindings.Bind(new HyperlinkButton { Padding = new Thickness(0), FontSize = 12, HorizontalAlignment = HorizontalAlignment.Left }, ContentProperty, nameof(Strings.Drive_PrivacyPolicy));
        privacy.Click += (_, _) => _ = TopLevel.GetTopLevel(this)?.Launcher.LaunchUriAsync(ProjectLinks.PrivacyPolicy(Loc.Language));

        Content = Body(singleView ? nameof(Strings.Connections_DriveHintSingleView) : nameof(Strings.Connections_DriveHint), _connect, _waiting, _connected, _reconnect, _unavailable, _error, privacy);
        _appSession.DriveSession.Changed += OnSessionChanged;
    }

    public override Geometry Icon => AppIcons.Cloud;

    public override string Title => "Google Drive";

    public override string Status => _connection switch
    {
        _ when !_appSession.DriveSession.IsAvailable => Loc.T(nameof(Strings.Connections_Unavailable)),
        _ when _isAuthorizing => Loc.T(nameof(Strings.Connections_Connecting)),
        DriveConnection.Connected => _accountName is null ? Loc.T(nameof(Strings.Drive_ConnectedNoAccount)) : Loc.F(nameof(Strings.Drive_Connected), _accountName),
        DriveConnection.ReconnectNeeded => Loc.T(nameof(Strings.Connections_ReconnectNeeded)),
        DriveConnection.NotConnected => Loc.T(nameof(Strings.Connections_NotConnected)),
        _ => string.Empty,
    };

    /// <summary>Whether the card offers to connect; for tests.</summary>
    internal bool ShowsConnect => _connect.IsVisible;

    /// <summary>Whether the card shows the account connected; for tests.</summary>
    internal bool ShowsConnected => _connected.IsVisible;

    /// <summary>Whether the card offers to reconnect; for tests.</summary>
    internal bool ShowsReconnect => _reconnect.IsVisible;

    /// <summary>Whether the card says it waits for the browser; for tests.</summary>
    internal bool ShowsWaiting => _waiting.IsVisible;

    /// <summary>The account line; for tests.</summary>
    internal string? Account => _account.Text;

    /// <summary>The error connecting showed, if any; for tests.</summary>
    internal string? Error => _error.IsVisible ? _error.Text : null;

    /// <summary>Brings the card up to date with the connection.</summary>
    public override async Task ActivateAsync()
    {
        var activation = ++_activation;
        var session = _appSession.DriveSession;
        var connection = await session.ConnectionAsync();
        var account = await session.AccountAsync();
        if (activation != _activation)
        {
            return;
        }
        var waiting = session.IsAuthorizing;
        _unavailable.IsVisible = !session.IsAvailable;
        _waiting.IsVisible = waiting;
        _connect.IsVisible = !waiting && connection == DriveConnection.NotConnected;
        _connect.IsEnabled = session.IsAvailable;
        _connected.IsVisible = !waiting && connection == DriveConnection.Connected;
        _reconnect.IsVisible = !waiting && connection == DriveConnection.ReconnectNeeded;
        _account.Text = account is null ? Loc.T(nameof(Strings.Drive_ConnectedNoAccount)) : Loc.F(nameof(Strings.Drive_Connected), account);
        _connection = connection;
        _accountName = account;
        _isAuthorizing = waiting;
        OnStatusChanged();
    }

    /// <summary>Connects in the browser, as Connect and Reconnect do; returns once it ended.</summary>
    internal async Task ConnectAsync()
    {
        _error.IsVisible = false;
        var connecting = _appSession.ConnectDriveAsync(DrivePick.None);
        await ActivateAsync();
        var authorization = await connecting;
        if (authorization.Status == DriveAuthorizationStatus.Failed)
        {
            _error.Text = Loc.F(nameof(Strings.Drive_ConnectFailed), authorization.Error ?? string.Empty);
            _error.IsVisible = true;
        }
        await ActivateAsync();
    }

    /// <summary>Stops following the connection once the settings window closes. An authorization in the browser runs on.</summary>
    public override void Detach() => _appSession.DriveSession.Changed -= OnSessionChanged;

    private DockPanel AccountRow(Control mark, TextBlock account)
    {
        var row = new DockPanel();
        var disconnect = DisconnectButton();
        DockPanel.SetDock(disconnect, Dock.Right);
        row.Children.Add(disconnect);
        row.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = AppTheme.Space2, Children = { mark, account } });
        return row;
    }

    private Button DisconnectButton()
    {
        var disconnect = LocBindings.Bind(new Button { VerticalAlignment = VerticalAlignment.Center }, ContentProperty, nameof(Strings.Drive_Disconnect));
        disconnect.Click += (_, _) =>
        {
            if (this.FindDialogHost() is { } owner)
            {
                _ = _appSession.DisconnectDriveAsync(owner);
            }
        };
        return disconnect;
    }

    private void OnSessionChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(() => _ = ActivateAsync());
}
