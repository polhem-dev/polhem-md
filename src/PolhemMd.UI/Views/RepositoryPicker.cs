using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.GitHub;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// Asks which GitHub repository to open as the workspace, from those the app is installed on, with a filter. Until
/// GitHub is connected it connects it in place; the settings' Connections page manages the repositories reached. A
/// desktop window holds it, or a card over a browser page; it says when it is done through <see cref="Finished"/>, and the
/// holder calls <see cref="LoadAsync"/> once it shows.
/// </summary>
internal sealed class RepositoryPicker : UserControl
{
    private readonly IGitHubSession _session;
    private readonly Func<GitHubClient> _client;
    private readonly Control _notConnectedView;
    private readonly Control _connectedView;
    private readonly TextBox _filter;
    private readonly ListBox _list;
    private readonly TextBlock _listStatus;
    private readonly Button _open;
    private readonly GitHubConnectForm _connect;
    private IReadOnlyList<GitHubRepository> _repositories = [];

    /// <param name="session">The GitHub sign-in.</param>
    /// <param name="client">The client that lists the repositories.</param>
    public RepositoryPicker(IGitHubSession session, Func<GitHubClient> client)
    {
        _session = session;
        _client = client;

        _connect = new GitHubConnectForm(session, centered: true);
        _connect.Connected += (_, _) =>
        {
            if (IsVisible)
            {
                _ = LoadAsync();
            }
        };
        _notConnectedView = NotConnected(_connect, session);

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
        cancel.Click += (_, _) => Finish();
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = AppTheme.Space2,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, AppTheme.Space3, 0, 0),
            Children = { cancel, _open },
        };
        var heading = LocBindings.Bind(new TextBlock { FontWeight = FontWeight.SemiBold, FontSize = 15, Margin = new Thickness(0, 0, 0, AppTheme.Space3) }, TextBlock.TextProperty, nameof(Strings.Repository_Title));
        var root = new DockPanel();
        DockPanel.SetDock(heading, Dock.Top);
        root.Children.Add(heading);
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);
        root.Children.Add(new Panel { Children = { _notConnectedView, _connectedView } });
        Content = root;
    }

    /// <summary>Raised once a repository was picked, or the picker was cancelled or asked for the settings.</summary>
    public event EventHandler? Finished;

    /// <summary>Stops connecting, once the picker is gone.</summary>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _connect.Cancel();
        base.OnDetachedFromVisualTree(e);
    }

    /// <summary>Ends the picker with what <see cref="Result"/> and <see cref="SettingsRequested"/> say.</summary>
    private void Finish() => Finished?.Invoke(this, EventArgs.Empty);

    /// <summary>The repository picked to open, or <see langword="null"/> while none is.</summary>
    public GitHubRepository? Result { get; private set; }

    /// <summary>Whether the picker ended to show the settings' Connections page.</summary>
    public bool SettingsRequested { get; private set; }

    /// <summary>Whether the picker points to the settings to connect GitHub; for tests.</summary>
    internal bool ShowsNotConnected => _notConnectedView.IsVisible;

    /// <summary>The code GitHub asks to type while connecting, or <see langword="null"/> while not connecting; for tests.</summary>
    internal string? SignInCode => _connect.Code;

    /// <summary>Why connecting failed, if it did; for tests.</summary>
    internal string? SignInError => _connect.Error;

    /// <summary>The repositories listed; for tests.</summary>
    internal IEnumerable<GitHubRepository> Repositories => _list.Items.OfType<GitHubRepository>();

    /// <summary>The message the list shows, such as an error, if any; for tests.</summary>
    internal string? Message => _listStatus.IsVisible ? _listStatus.Text : null;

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

    /// <summary>Connects GitHub, as the Connect button does, and then lists the repositories; for tests.</summary>
    internal Task SignInAsync() => _connect.SignInAsync();

    /// <summary>What shows in place of the repositories until GitHub is connected, around <paramref name="connect"/>.</summary>
    internal static StackPanel NotConnected(Control connect, IGitHubSession session)
    {
        var icon = AppTheme.Bind(new IconGlyph(AppIcons.GitHub, 32) { HorizontalAlignment = HorizontalAlignment.Center }, TextElement.ForegroundProperty, AppTheme.SecondaryText);
        var title = Title(nameof(Strings.GitHub_NotConnected));
        var connecting = Title(nameof(Strings.GitHub_Connecting));
        connecting.IsVisible = false;
        var hint = LocBindings.Bind(
            AppTheme.Secondary(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center }),
            TextBlock.TextProperty,
            session.ConnectsWithCode ? nameof(Strings.Repository_SignInHint) : nameof(Strings.Repository_SignInHintPopup));
        if (connect is GitHubConnectForm form && !session.ConnectsWithCode)
        {
            // While GitHub is open in its popup, only what to do there shows.
            form.ConnectingChanged += (_, _) =>
            {
                title.IsVisible = hint.IsVisible = !form.IsConnecting;
                connecting.IsVisible = form.IsConnecting;
            };
        }
        return new StackPanel
        {
            Spacing = AppTheme.Space2,
            Margin = new Thickness(AppTheme.Space4),
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = false,
            Children = { icon, title, connecting, hint, new Border { Height = AppTheme.Space1 }, connect },
        };

        static TextBlock Title(string key) => LocBindings.Bind(
            new TextBlock { FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, TextWrapping = TextWrapping.Wrap }, TextBlock.TextProperty, key);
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
        catch (GitHubException ex) when (ex.Failure == GitHubFailure.SignInNeeded)
        {
            // The sign-in ran out; the session has forgotten it, so the way to connect shows again.
            await LoadAsync();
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
            Finish();
        }
    }

    private void AskForSettings()
    {
        SettingsRequested = true;
        Finish();
    }
}
