using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.GitHub;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// Asks which GitHub repository to open as the window's workspace, from those the app is installed on, with a filter.
/// Until GitHub is connected it connects it in place, with the code GitHub asks for; the settings' Connections page
/// manages the repositories reached.
/// </summary>
internal sealed class GitHubRepositoryDialog : Window
{
    private readonly GitHubSession _session;
    private readonly Func<GitHubClient> _client;
    private readonly Control _notConnectedView;
    private readonly Control _connectedView;
    private readonly TextBox _filter;
    private readonly ListBox _list;
    private readonly TextBlock _listStatus;
    private readonly Button _open;
    private readonly Button _connect;
    private readonly Control _code;
    private readonly SelectableTextBlock _codeText;
    private readonly Button _openGitHub;
    private readonly TextBlock _waiting;
    private readonly TextBlock _signInError;
    private CancellationTokenSource? _signingIn;
    private GitHubDeviceCode? _device;
    private IReadOnlyList<GitHubRepository> _repositories = [];

    public GitHubRepositoryDialog(GitHubSession session, Func<GitHubClient> client)
    {
        _session = session;
        _client = client;
        Width = 460;
        Height = 480;
        MinHeight = 320;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        LocBindings.Bind(this, TitleProperty, nameof(Strings.Repository_Title));

        _connect = LocBindings.Bind(new Button { HorizontalAlignment = HorizontalAlignment.Center }, ContentProperty, nameof(Strings.GitHub_Connect));
        _connect.Classes.Add("accent");
        _connect.Click += (_, _) => _ = SignInAsync();
        _codeText = new SelectableTextBlock { FontSize = 22, FontWeight = FontWeight.SemiBold, FontFamily = AppFonts.Code, HorizontalAlignment = HorizontalAlignment.Center };
        _openGitHub = LocBindings.Bind(new Button { IsEnabled = false }, ContentProperty, nameof(Strings.GitHub_SignInOpen));
        _openGitHub.Classes.Add("accent");
        _openGitHub.Click += (_, _) => _ = OpenGitHubAsync();
        var cancelSignIn = LocBindings.Bind(new Button(), ContentProperty, nameof(Strings.Action_Cancel));
        cancelSignIn.Click += (_, _) => _signingIn?.Cancel();
        _waiting = LocBindings.Bind(
            AppTheme.Secondary(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, IsVisible = false }),
            TextBlock.TextProperty,
            nameof(Strings.GitHub_SignInWaiting));
        _code = new StackPanel
        {
            Spacing = AppTheme.Space2,
            IsVisible = false,
            Children =
            {
                _codeText,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = AppTheme.Space2, HorizontalAlignment = HorizontalAlignment.Center, Children = { _openGitHub, cancelSignIn } },
                _waiting,
            },
        };
        _signInError = AppTheme.Bind(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, IsVisible = false }, TextBlock.ForegroundProperty, AppTheme.ErrorText);
        var notConnectedIcon = AppTheme.Bind(new IconGlyph(AppIcons.GitHub, 32) { HorizontalAlignment = HorizontalAlignment.Center }, TextElement.ForegroundProperty, AppTheme.SecondaryText);
        _notConnectedView = new StackPanel
        {
            Spacing = AppTheme.Space2,
            Margin = new Thickness(AppTheme.Space4),
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = false,
            Children =
            {
                notConnectedIcon,
                LocBindings.Bind(new TextBlock { FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, TextWrapping = TextWrapping.Wrap }, TextBlock.TextProperty, nameof(Strings.GitHub_NotConnected)),
                LocBindings.Bind(
                    AppTheme.Secondary(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center }),
                    TextBlock.TextProperty,
                    nameof(Strings.Repository_SignInHint)),
                new Border { Height = AppTheme.Space1 },
                _connect,
                _code,
                _signInError,
            },
        };

        _filter = LocBindings.Bind(new TextBox(), TextBox.PlaceholderTextProperty, nameof(Strings.GitHub_Filter));
        _filter.TextChanged += (_, _) => ApplyFilter();
        _filter.KeyDown += (_, e) =>
        {
            if (e.Key is Key.Down or Key.Up)
            {
                MoveSelection(e.Key == Key.Down ? 1 : -1);
                e.Handled = true;
            }
        };
        _list = new ListBox
        {
            FontSize = 13,
            ItemTemplate = new FuncDataTemplate<GitHubRepository>((repository, _) =>
            {
                var name = new TextBlock { Text = repository?.Name, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
                var owner = AppTheme.Secondary(new TextBlock { Text = repository?.Owner, FontSize = 11, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
                ToolTip.SetTip(name, repository?.FullName);
                return new StackPanel { Children = { name, owner } };
            }),
        };
        _list.SelectionChanged += (_, _) => _open!.IsEnabled = _list.SelectedItem is GitHubRepository;
        _list.DoubleTapped += (_, _) => OpenSelected();
        _listStatus = AppTheme.Secondary(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, IsVisible = false });

        var manage = LocBindings.Bind(new Button { Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center }, ContentProperty, nameof(Strings.GitHub_ManageRepositories));
        manage.Foreground = AppTheme.AccentForeground;
        manage.Click += (_, _) => AskForSettings();
        var refresh = new IconButton(AppIcons.RefreshCw, nameof(Strings.Sidebar_Refresh)) { VerticalAlignment = VerticalAlignment.Center };
        refresh.Click += (_, _) => _ = ListAsync();
        var tools = new DockPanel();
        DockPanel.SetDock(refresh, Dock.Right);
        tools.Children.Add(refresh);
        tools.Children.Add(manage);

        var top = new StackPanel { Spacing = AppTheme.Space2, Children = { _filter, _listStatus } };
        var connected = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        connected.Children.Add(top);
        DockPanel.SetDock(tools, Dock.Bottom);
        connected.Children.Add(tools);
        _list.Margin = new Thickness(0, AppTheme.Space2);
        connected.Children.Add(_list);
        _connectedView = connected;

        _open = LocBindings.Bind(new Button { MinWidth = 84, IsDefault = true, IsEnabled = false, HorizontalContentAlignment = HorizontalAlignment.Center }, ContentProperty, nameof(Strings.Url_Open));
        _open.Classes.Add("accent");
        _open.Click += (_, _) => OpenSelected();
        var cancel = LocBindings.Bind(new Button { MinWidth = 84, IsCancel = true, HorizontalContentAlignment = HorizontalAlignment.Center }, ContentProperty, nameof(Strings.Action_Cancel));
        cancel.Click += (_, _) => Close();
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = AppTheme.Space2,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, AppTheme.Space3, 0, 0),
            Children = { cancel, _open },
        };
        var heading = LocBindings.Bind(new TextBlock { FontWeight = FontWeight.SemiBold, FontSize = 15, Margin = new Thickness(0, 0, 0, AppTheme.Space3) }, TextBlock.TextProperty, nameof(Strings.Repository_Title));
        var root = new DockPanel { Margin = new Thickness(AppTheme.Space4 + AppTheme.Space1) };
        DockPanel.SetDock(heading, Dock.Top);
        root.Children.Add(heading);
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);
        root.Children.Add(new Panel { Children = { _notConnectedView, _connectedView } });
        Content = root;

        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Close();
            }
        };
        Opened += (_, _) => _ = LoadAsync();
        Closed += (_, _) => _signingIn?.Cancel();
    }

    /// <summary>The repository picked to open, or <see langword="null"/> while none is.</summary>
    public GitHubRepository? Result { get; private set; }

    /// <summary>Whether the dialog closed to show the settings' Connections page.</summary>
    public bool SettingsRequested { get; private set; }

    /// <summary>Whether the dialog points to the settings to connect GitHub; for tests.</summary>
    internal bool ShowsNotConnected => _notConnectedView.IsVisible;

    /// <summary>The code GitHub asks to type while connecting, or <see langword="null"/> while not connecting; for tests.</summary>
    internal string? SignInCode => _code.IsVisible ? _codeText.Text : null;

    /// <summary>Why connecting failed, if it did; for tests.</summary>
    internal string? SignInError => _signInError.IsVisible ? _signInError.Text : null;

    /// <summary>The repositories listed; for tests.</summary>
    internal IEnumerable<GitHubRepository> Repositories => _list.Items.OfType<GitHubRepository>();

    /// <summary>The message the list shows, such as an error, if any; for tests.</summary>
    internal string? Message => _listStatus.IsVisible ? _listStatus.Text : null;

    /// <summary>
    /// Shows the dialog over <paramref name="owner"/>. Returns the repository picked, or <see langword="null"/> when it was
    /// cancelled; <paramref name="showSettings"/> is called when the user asked for the settings' Connections page.
    /// </summary>
    public static async Task<GitHubRepository?> ShowAsync(Window owner, GitHubSession session, Func<GitHubClient> client, Action showSettings)
    {
        var dialog = new GitHubRepositoryDialog(session, client);
        await dialog.ShowDialog(owner);
        if (dialog.SettingsRequested)
        {
            showSettings();
        }
        return dialog.Result;
    }

    /// <summary>Filters the list by <paramref name="text"/>, as typing in the filter does; for tests.</summary>
    internal void Filter(string text)
    {
        _filter.Text = text;
        ApplyFilter();
    }

    /// <summary>Opens the repository at <paramref name="index"/> in the list, as a double click does; for tests.</summary>
    internal void Pick(int index)
    {
        _list.SelectedIndex = index;
        OpenSelected();
    }

    /// <summary>Shows the way to connect GitHub, or the repositories the app is installed on.</summary>
    internal async Task LoadAsync()
    {
        var connected = await _session.IsSignedInAsync();
        _notConnectedView.IsVisible = !connected;
        _connectedView.IsVisible = connected;
        _open.IsVisible = connected;
        if (connected)
        {
            _filter.Focus();
            await ListAsync();
        }
    }

    /// <summary>
    /// Connects GitHub, as the Connect button does: shows the code GitHub asks for, and once the user entered it there,
    /// lists the repositories. Returns once connected, or once it ended otherwise.
    /// </summary>
    internal async Task SignInAsync()
    {
        if (_signingIn is { } earlier)
        {
            await earlier.CancelAsync();
        }
        using var cancel = new CancellationTokenSource();
        _signingIn = cancel;
        _connect.IsVisible = false;
        _signInError.IsVisible = false;
        _codeText.Text = "…";
        _waiting.IsVisible = false;
        _openGitHub.IsEnabled = false;
        _code.IsVisible = true;
        var connected = false;
        try
        {
            _device = await _session.SignIn.StartAsync(cancel.Token);
            _codeText.Text = _device.UserCode;
            _openGitHub.IsEnabled = true;
            var token = await _session.SignIn.WaitAsync(_device, cancel.Token);
            await _session.SignedInAsync(token);
            connected = true;
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            // The user cancelled connecting, or closed the dialog.
        }
        catch (GitHubException ex)
        {
            _signInError.Text = Loc.F(nameof(Strings.GitHub_SignInFailed), ex.Message);
            _signInError.IsVisible = true;
        }
        finally
        {
            if (_signingIn == cancel)
            {
                _signingIn = null;
            }
            _device = null;
            _code.IsVisible = false;
            _connect.IsVisible = true;
        }
        if (connected && IsVisible)
        {
            await LoadAsync();
        }
    }

    /// <summary>Copies the code and opens GitHub's page to enter it, as the Open GitHub button does.</summary>
    private async Task OpenGitHubAsync()
    {
        if (_device is not { } device)
        {
            return;
        }
        if (Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(device.UserCode);
        }
        await Launcher.LaunchUriAsync(device.VerificationUri);
        _waiting.IsVisible = true;
    }

    private async Task ListAsync()
    {
        _repositories = [];
        _list.ItemsSource = null;
        _listStatus.Text = Loc.T(nameof(Strings.GitHub_RepositoryLoading));
        _listStatus.IsVisible = true;
        try
        {
            _repositories = await _client().InstalledRepositoriesAsync(CancellationToken.None);
            _listStatus.Text = Loc.T(nameof(Strings.GitHub_RepositoryNone));
            _listStatus.IsVisible = _repositories.Count == 0;
            ApplyFilter();
        }
        catch (GitHubException ex)
        {
            _listStatus.Text = ex.Message;
        }
    }

    private void ApplyFilter()
    {
        var text = _filter.Text?.Trim() ?? string.Empty;
        _list.ItemsSource = text.Length == 0
            ? _repositories
            : [.. _repositories.Where(r => r.FullName.Contains(text, StringComparison.OrdinalIgnoreCase))];
        _list.SelectedIndex = _list.ItemCount > 0 ? 0 : -1;
    }

    /// <summary>Moves the selection in the list while the caret stays in the filter, as the arrow keys do.</summary>
    private void MoveSelection(int step)
    {
        if (_list.ItemCount > 0)
        {
            _list.SelectedIndex = Math.Clamp(_list.SelectedIndex + step, 0, _list.ItemCount - 1);
        }
    }

    private void OpenSelected()
    {
        if (_list.SelectedItem is GitHubRepository repository)
        {
            Result = repository;
            Close();
        }
    }

    private void AskForSettings()
    {
        SettingsRequested = true;
        Close();
    }
}
