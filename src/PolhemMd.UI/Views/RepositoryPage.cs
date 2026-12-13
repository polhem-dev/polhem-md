using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.GitHub;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The single-view UI's way to pick a GitHub repository to open, from those the app is installed on, with a filter, as
/// the desktop's repository dialog does. Until GitHub is connected it points to the settings' Connections page, which
/// connects it, or takes a pasted personal access token in place where the app asks for one.
/// </summary>
internal sealed class RepositoryPage : ContentPage
{
    private readonly MainView _main;
    private readonly AppSessionBase _appSession;
    private readonly Control _notConnected;
    private readonly Control _connected;
    private readonly StackPanel _list = new();
    private readonly TextBlock _status;
    private IReadOnlyList<GitHubRepository> _repositories = [];

    public RepositoryPage(MainView main, AppSessionBase appSession)
    {
        _main = main;
        _appSession = appSession;
        Header = MainView.PageTitle(Loc.T(nameof(Strings.Repository_Title)));

        var connect = LocBindings.Bind(new Button { HorizontalAlignment = HorizontalAlignment.Center }, ContentProperty, nameof(Strings.GitHub_Connect));
        connect.Classes.Add("accent");
        connect.Click += (_, _) => _ = main.ShowSettingsAsync(SettingsPage.Connections);
        ConnectButton = connect;
        var icon = AppTheme.Bind(new IconGlyph(AppIcons.GitHub, 32) { HorizontalAlignment = HorizontalAlignment.Center }, TextElement.ForegroundProperty, AppTheme.SecondaryText);
        _notConnected = new StackPanel
        {
            Spacing = AppTheme.Space2,
            Margin = new Thickness(AppTheme.Space4),
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = false,
            Children =
            {
                icon,
                LocBindings.Bind(new TextBlock { FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, TextWrapping = TextWrapping.Wrap }, TextBlock.TextProperty, nameof(Strings.GitHub_NotConnected)),
                LocBindings.Bind(
                    AppTheme.Secondary(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center }),
                    TextBlock.TextProperty,
                    appSession.GitHubByToken ? nameof(Strings.Repository_SignInHintToken) : nameof(Strings.Repository_SignInHint)),
                new Border { Height = AppTheme.Space1 },
            },
        };
        if (appSession.GitHubByToken)
        {
            TokenForm = new GitHubTokenForm(appSession.GitHubSession, () => appSession.GitHubClient, brief: true);
            TokenForm.Connected += (_, _) => Loading = LoadAsync();
            ((StackPanel)_notConnected).Children.Add(TokenForm);
        }
        else
        {
            ((StackPanel)_notConnected).Children.Add(connect);
        }

        Filter = LocBindings.Bind(new TextBox { Margin = new Thickness(AppTheme.Space4, AppTheme.Space2) }, TextBox.PlaceholderTextProperty, nameof(Strings.GitHub_Filter));
        Filter.TextChanged += (_, _) => Fill();
        _status = AppTheme.Secondary(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(AppTheme.Space4, AppTheme.Space2), IsVisible = false });
        var refresh = new IconButton(AppIcons.RefreshCw, nameof(Strings.Sidebar_Refresh));
        refresh.Click += (_, _) => _ = LoadAsync();
        MainView.SetCommandBar(this, refresh);
        var connected = new DockPanel { IsVisible = false };
        var top = new StackPanel { Children = { Filter, _status } };
        DockPanel.SetDock(top, Dock.Top);
        connected.Children.Add(top);
        connected.Children.Add(new ScrollViewer { Content = _list });
        _connected = connected;
        Content = new Panel { Children = { _notConnected, _connected } };
    }

    /// <summary>Filters the repositories by name.</summary>
    internal TextBox Filter { get; }

    /// <summary>Opens the settings at GitHub's card while GitHub is not connected.</summary>
    internal Button ConnectButton { get; }

    /// <summary>Where the token is pasted, when GitHub connects with one.</summary>
    internal GitHubTokenForm? TokenForm { get; }

    /// <summary>Whether the page points to the settings to connect GitHub.</summary>
    internal bool ShowsNotConnected => _notConnected.IsVisible;

    /// <summary>The rows of the repositories listed.</summary>
    internal IEnumerable<Button> Rows => _list.Children.OfType<Button>();

    /// <summary>The listing that showing the page started; for tests.</summary>
    internal Task Loading { get; private set; } = Task.CompletedTask;

    protected override Type StyleKeyOverride => typeof(ContentPage);

    /// <summary>Lists the repositories again each time the page shows, as after GitHub was connected in the settings.</summary>
    protected override void OnNavigatedTo(NavigatedToEventArgs args)
    {
        base.OnNavigatedTo(args);
        Loading = LoadAsync();
    }

    private async Task LoadAsync()
    {
        var connected = await _appSession.GitHubSession.IsSignedInAsync();
        _notConnected.IsVisible = !connected;
        _connected.IsVisible = connected;
        if (!connected)
        {
            return;
        }
        _repositories = [];
        _list.Children.Clear();
        _status.Text = Loc.T(nameof(Strings.GitHub_RepositoryLoading));
        _status.IsVisible = true;
        try
        {
            _repositories = _appSession.GitHubByToken
                ? await _appSession.GitHubClient.UserRepositoriesAsync(CancellationToken.None)
                : await _appSession.GitHubClient.InstalledRepositoriesAsync(CancellationToken.None);
            _status.Text = Loc.T(nameof(Strings.GitHub_RepositoryNone));
            _status.IsVisible = _repositories.Count == 0;
            Fill();
        }
        catch (GitHubException ex)
        {
            _status.Text = ex.Message;
        }
    }

    private void Fill()
    {
        var text = Filter.Text?.Trim() ?? string.Empty;
        _list.Children.Clear();
        foreach (var repository in _repositories.Where(r => text.Length == 0 || r.FullName.Contains(text, StringComparison.OrdinalIgnoreCase)))
        {
            var row = PageRow.Create(AppIcons.GitHub, new TextBlock { Text = repository.Name }, repository.Owner, opensPage: true);
            row.Click += (_, _) => _ = _main.OpenRepositoryAsync(repository, this);
            _list.Children.Add(row);
        }
    }
}
