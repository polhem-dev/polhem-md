using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Templates;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PolhemMd.GitHub;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The settings' Connections page: one card for each service Polhem MD connects to. The GitHub card connects with
/// GitHub's device code, shows the account connected with a way to disconnect, and lists where the GitHub App is
/// installed. Changes apply at once, so the page keeps no draft.
/// </summary>
internal sealed class ConnectionSettingsPage : UserControl
{
    private readonly AppSession _appSession;
    private readonly Control _signedOut;
    private readonly Control _signedIn;
    private readonly Button _connect;
    private readonly Control _code;
    private readonly SelectableTextBlock _codeText;
    private readonly Button _openGitHub;
    private readonly TextBlock _waiting;
    private readonly TextBlock _error;
    private readonly TextBlock _account;
    private readonly ItemsControl _installations;
    private readonly TextBlock _installationsStatus;
    private readonly DriveConnectionCard _drive;
    private CancellationTokenSource? _signingIn;
    private int _activation;

    public ConnectionSettingsPage(AppSession appSession)
    {
        _appSession = appSession;

        _connect = Loc.Bind(new Button { HorizontalAlignment = HorizontalAlignment.Left }, ContentProperty, nameof(Strings.GitHub_Connect));
        _connect.Classes.Add("accent");
        _connect.Click += (_, _) => _ = SignInAsync();
        _codeText = new SelectableTextBlock { FontSize = 22, FontWeight = FontWeight.SemiBold, FontFamily = AppFonts.Code };
        _openGitHub = Loc.Bind(new Button(), ContentProperty, nameof(Strings.GitHub_SignInOpen));
        _openGitHub.Classes.Add("accent");
        _waiting = Loc.Bind(AppTheme.Secondary(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, IsVisible = false }), TextBlock.TextProperty, nameof(Strings.GitHub_SignInWaiting));
        var cancel = Loc.Bind(new Button(), ContentProperty, nameof(Strings.Action_Cancel));
        cancel.Click += (_, _) => _signingIn?.Cancel();
        _code = new StackPanel
        {
            Spacing = AppTheme.Space2,
            IsVisible = false,
            Children =
            {
                _codeText,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = AppTheme.Space2, Children = { _openGitHub, cancel } },
                _waiting,
            },
        };
        _error = AppTheme.Bind(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, IsVisible = false }, TextBlock.ForegroundProperty, AppTheme.ErrorText);
        _signedOut = new StackPanel { Spacing = AppTheme.Space3, Children = { _connect, _code } };

        _account = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        var disconnect = Loc.Bind(new Button { VerticalAlignment = VerticalAlignment.Center }, ContentProperty, nameof(Strings.GitHub_Disconnect));
        disconnect.Click += (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is Window owner)
            {
                _ = _appSession.SignOutOfGitHubAsync(owner);
            }
        };
        var accountRow = new DockPanel();
        DockPanel.SetDock(disconnect, Dock.Right);
        accountRow.Children.Add(disconnect);
        accountRow.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = AppTheme.Space2, Children = { Checked(), _account } });

        _installations = new ItemsControl { ItemTemplate = new FuncDataTemplate<GitHubInstallation>((installation, _) => InstallationRow(installation)) };
        _installationsStatus = AppTheme.Secondary(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, IsVisible = false });
        var install = Loc.Bind(new Button { HorizontalAlignment = HorizontalAlignment.Left }, ContentProperty, nameof(Strings.GitHub_RepositoryInstall));
        install.Click += (_, _) => _ = TopLevel.GetTopLevel(this)?.Launcher.LaunchUriAsync(GitHubApp.InstallPage);
        var app = new StackPanel
        {
            Spacing = AppTheme.Space2,
            Children =
            {
                new TextBlock { Text = "Polhem MD GitHub App", FontWeight = FontWeight.SemiBold },
                Loc.Bind(AppTheme.Secondary(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap }), TextBlock.TextProperty, nameof(Strings.GitHub_AppHint)),
                _installations,
                _installationsStatus,
                install,
            },
        };
        _signedIn = new StackPanel { Spacing = AppTheme.Space3, IsVisible = false, Children = { Section(accountRow), Section(app) } };

        _drive = new DriveConnectionCard(appSession);
        Content = new ScrollViewer
        {
            Content = new StackPanel
            {
                Spacing = AppTheme.Space4,
                Children = { Card(AppIcons.GitHub, "GitHub", nameof(Strings.Connections_GitHubHint), _signedOut, _signedIn, _error), _drive },
            },
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
        };

        _appSession.GitHubSession.Changed += OnSessionChanged;
    }

    /// <summary>The Google Drive card.</summary>
    internal DriveConnectionCard Drive => _drive;

    /// <summary>Whether the card offers to connect GitHub; for tests.</summary>
    internal bool ShowsConnect => _signedOut.IsVisible;

    /// <summary>Whether the card shows the account connected; for tests.</summary>
    internal bool ShowsConnected => _signedIn.IsVisible;

    /// <summary>The account line, such as "Connected as @octo"; for tests.</summary>
    internal string? Account => _account.Text;

    /// <summary>Where the GitHub App is installed, as listed; for tests.</summary>
    internal IEnumerable<GitHubInstallation> Installations => _installations.Items.OfType<GitHubInstallation>();

    /// <summary>The device code shown while connecting; for tests.</summary>
    internal string? Code => _code.IsVisible ? _codeText.Text : null;

    /// <summary>The error connecting showed, if any; for tests.</summary>
    internal string? Error => _error.IsVisible ? _error.Text : null;

    /// <summary>Brings the card up to date: the connect button, or the account and where the app is installed.</summary>
    public async Task ActivateAsync()
    {
        _ = _drive.ActivateAsync();
        await ActivateGitHubAsync();
    }

    private async Task ActivateGitHubAsync()
    {
        var activation = ++_activation;
        var signedIn = await _appSession.GitHubSession.IsSignedInAsync();
        if (activation != _activation)
        {
            return;
        }
        _signedOut.IsVisible = !signedIn;
        _signedIn.IsVisible = signedIn;
        if (!signedIn)
        {
            return;
        }
        _error.IsVisible = false;
        _account.Text = Loc.T(nameof(Strings.GitHub_ConnectedChecking));
        _installations.ItemsSource = null;
        _installationsStatus.Text = Loc.T(nameof(Strings.GitHub_RepositoryLoading));
        _installationsStatus.IsVisible = true;
        var client = _appSession.GitHubClient;
        try
        {
            var login = await client.UserLoginAsync(CancellationToken.None);
            var installations = await client.InstallationsAsync(CancellationToken.None);
            if (activation != _activation)
            {
                return;
            }
            _account.Text = Loc.F(nameof(Strings.GitHub_Connected), login);
            _installations.ItemsSource = installations;
            _installationsStatus.Text = Loc.T(nameof(Strings.GitHub_AppNone));
            _installationsStatus.IsVisible = installations.Count == 0;
        }
        catch (GitHubException ex)
        {
            if (activation == _activation)
            {
                _installationsStatus.Text = ex.Message;
            }
        }
    }

    /// <summary>Connects GitHub, as the Connect button does; returns once connected, or once it ended otherwise.</summary>
    internal async Task SignInAsync()
    {
        if (_signingIn is { } earlier)
        {
            await earlier.CancelAsync();
        }
        using var cancel = new CancellationTokenSource();
        _signingIn = cancel;
        _connect.IsVisible = false;
        _error.IsVisible = false;
        _codeText.Text = "…";
        _waiting.IsVisible = false;
        _openGitHub.IsEnabled = false;
        _code.IsVisible = true;
        try
        {
            var device = await _appSession.GitHubSession.SignIn.StartAsync(cancel.Token);
            _codeText.Text = device.UserCode;
            _openGitHub.IsEnabled = true;
            void Open(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => _ = OpenGitHubAsync(device);
            _openGitHub.Click += Open;
            try
            {
                var token = await _appSession.GitHubSession.SignIn.WaitAsync(device, cancel.Token);
                await _appSession.GitHubSession.SignedInAsync(token);
            }
            finally
            {
                _openGitHub.Click -= Open;
            }
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            // The user cancelled connecting.
        }
        catch (GitHubException ex)
        {
            _error.Text = Loc.F(nameof(Strings.GitHub_SignInFailed), ex.Message);
            _error.IsVisible = true;
        }
        finally
        {
            if (_signingIn == cancel)
            {
                _signingIn = null;
            }
            _code.IsVisible = false;
            _connect.IsVisible = true;
        }
    }

    /// <summary>Cancels connecting, as the Cancel button does; for tests.</summary>
    internal void CancelSignIn() => _signingIn?.Cancel();

    /// <summary>Stops following the GitHub sign-in, and cancels connecting, once the settings window closes.</summary>
    public void Detach()
    {
        _appSession.GitHubSession.Changed -= OnSessionChanged;
        _signingIn?.Cancel();
        _drive.Detach();
    }

    private async Task OpenGitHubAsync(GitHubDeviceCode device)
    {
        if (TopLevel.GetTopLevel(this) is not { } top)
        {
            return;
        }
        if (top.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(device.UserCode);
        }
        await top.Launcher.LaunchUriAsync(device.VerificationUri);
        _waiting.IsVisible = true;
    }

    private void OnSessionChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(() => _ = ActivateGitHubAsync());

    private static Grid InstallationRow(GitHubInstallation? installation)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"), Margin = new Thickness(0, 2) };
        if (installation is null)
        {
            return row;
        }
        var check = Checked();
        var account = new TextBlock { Text = installation.Account, Margin = new Thickness(AppTheme.Space2, 0), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        var kind = AppTheme.Secondary(new TextBlock
        {
            FontSize = 12,
            Margin = new Thickness(0, 0, AppTheme.Space3, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Text = Loc.T(installation.Organization ? nameof(Strings.GitHub_AppOrganization) : nameof(Strings.GitHub_AppPersonal)),
        });
        var reach = AppTheme.Secondary(new TextBlock
        {
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
            Text = Loc.T(installation.AllRepositories ? nameof(Strings.GitHub_AppAll) : nameof(Strings.GitHub_AppSelected)),
        });
        Grid.SetColumn(account, 1);
        Grid.SetColumn(kind, 2);
        Grid.SetColumn(reach, 3);
        row.Children.Add(check);
        row.Children.Add(account);
        row.Children.Add(kind);
        row.Children.Add(reach);
        return row;
    }

    /// <summary>A service's card: its icon, its name and what connecting it does, above <paramref name="body"/>.</summary>
    internal static Border Card(Avalonia.Media.Geometry icon, string name, string hintKey, params Control[] body)
    {
        var glyph = new IconGlyph(icon, 24) { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, AppTheme.Space3, 0) };
        var title = new StackPanel
        {
            Spacing = 2,
            Children =
            {
                new TextBlock { Text = name, FontSize = 15, FontWeight = FontWeight.SemiBold },
                Loc.Bind(AppTheme.Secondary(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap }), TextBlock.TextProperty, hintKey),
            },
        };
        var heading = new DockPanel();
        DockPanel.SetDock(glyph, Dock.Left);
        heading.Children.Add(glyph);
        heading.Children.Add(title);
        var content = new StackPanel { Spacing = AppTheme.Space4, Children = { heading } };
        content.Children.AddRange(body);
        return AppTheme.Bind(
            new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = AppTheme.MediumRadius,
                Padding = new Thickness(AppTheme.Space4),
                Child = content,
            },
            Border.BorderBrushProperty,
            AppTheme.Divider);
    }

    /// <summary>The check that marks what is set up.</summary>
    internal static IconGlyph Checked()
    {
        var glyph = new IconGlyph(AppIcons.CircleCheck, 16) { VerticalAlignment = VerticalAlignment.Center };
        TextElement.SetForeground(glyph, AppTheme.AccentForeground);
        return glyph;
    }

    /// <summary>A shaded part of the card.</summary>
    internal static Border Section(Control content) => AppTheme.Bind(
        new Border { CornerRadius = AppTheme.MediumRadius, Padding = new Thickness(AppTheme.Space3), Child = content },
        Border.BackgroundProperty,
        AppTheme.PanelBackground);
}
