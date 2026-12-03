using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PolhemMd.Folders;
using PolhemMd.GitHub;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The sidebar's GitHub panel, for browsing: the repositories the app is installed on to choose from, or the Markdown
/// files of the repository picked, whose name heads the files and opens the repositories to switch to. Connecting and
/// disconnecting GitHub live in the settings' Connections page; until then the panel points there.
/// </summary>
internal sealed class GitHubPanel : UserControl, IDisposable
{
    private readonly GitHubSession _session;
    private readonly Func<GitHubClient> _client;
    private readonly AppSettings _settings;
    private readonly Control _notConnectedView;
    private readonly Control _connectedView;
    private readonly Control _chooseView;
    private readonly Button _picker;
    private readonly TextBlock _pickerText;
    private readonly Flyout _pickerFlyout;
    private readonly TextBox _filter;
    private readonly ListBox _flyoutList;
    private readonly ListBox _list;
    private readonly TextBlock _listStatus;
    private IReadOnlyList<GitHubRepository> _repositories = [];
    private bool _listed;
    private bool _restored;
    private bool _showTree;
    private bool _picking;

    public GitHubPanel(GitHubSession session, Func<GitHubClient> client, AppSettings settings)
    {
        _session = session;
        _client = client;
        _settings = settings;
        Tree = new FolderSidebar();

        var connect = Loc.Bind(new Button { HorizontalAlignment = HorizontalAlignment.Center }, ContentProperty, nameof(Strings.GitHub_ConnectInSettings));
        connect.Classes.Add("accent");
        connect.Click += (_, _) => ConnectRequested?.Invoke(this, EventArgs.Empty);
        var notConnectedIcon = AppTheme.Bind(new IconGlyph(AppIcons.GitHub, 32) { HorizontalAlignment = HorizontalAlignment.Center }, TextElement.ForegroundProperty, AppTheme.SecondaryText);
        _notConnectedView = new StackPanel
        {
            Spacing = AppTheme.Space2,
            Margin = new Thickness(AppTheme.Space4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                notConnectedIcon,
                Loc.Bind(new TextBlock { FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, TextWrapping = TextWrapping.Wrap }, TextBlock.TextProperty, nameof(Strings.GitHub_NotConnected)),
                Loc.Bind(
                    AppTheme.Secondary(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center }),
                    TextBlock.TextProperty,
                    nameof(Strings.GitHub_NotConnectedHint)),
                new Border { Height = AppTheme.Space1 },
                connect,
            },
        };

        // The picker reads as the header of the repository's files, as the folder's name heads a folder's.
        _pickerText = AppTheme.Secondary(new TextBlock { FontSize = 11, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        var chevron = AppTheme.Bind(new IconGlyph(AppIcons.ChevronDown, 12) { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(AppTheme.Space1, 0, 0, 0) }, TextElement.ForegroundProperty, AppTheme.SecondaryText);
        var pickerContent = new DockPanel();
        DockPanel.SetDock(chevron, Dock.Right);
        pickerContent.Children.Add(chevron);
        pickerContent.Children.Add(_pickerText);
        _picker = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(AppTheme.Space1, 2),
            Margin = new Thickness(-AppTheme.Space1, 0, 0, 0),
            Content = pickerContent,
        };
        Loc.Bind(_picker, Avalonia.Automation.AutomationProperties.NameProperty, nameof(Strings.GitHub_PickRepository));

        _filter = Loc.Bind(new TextBox { FontSize = 12 }, TextBox.PlaceholderTextProperty, nameof(Strings.GitHub_Filter));
        _filter.TextChanged += (_, _) => ApplyFilter();
        _flyoutList = RepositoryList();
        _flyoutList.MaxHeight = 280;
        _flyoutList.SelectionChanged += (_, _) => OnPicked(_flyoutList);
        var manage = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            FontSize = 12,
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = AppTheme.Space2,
                Children =
                {
                    new IconGlyph(AppIcons.Settings, 14) { VerticalAlignment = VerticalAlignment.Center },
                    Loc.Bind(new TextBlock { VerticalAlignment = VerticalAlignment.Center }, TextBlock.TextProperty, nameof(Strings.GitHub_ManageRepositories)),
                },
            },
        };
        manage.Click += (_, _) =>
        {
            _pickerFlyout!.Hide();
            ConnectRequested?.Invoke(this, EventArgs.Empty);
        };
        var divider = AppTheme.Bind(new Border { Height = 1, Margin = new Thickness(0, AppTheme.Space1) }, Border.BackgroundProperty, AppTheme.Divider);
        var flyoutContent = new StackPanel { Spacing = AppTheme.Space1, Children = { _filter, _flyoutList, divider, manage } };
        _pickerFlyout = new Flyout { Placement = PlacementMode.BottomEdgeAlignedLeft, Content = flyoutContent };
        _pickerFlyout.Opening += (_, _) =>
        {
            flyoutContent.Width = Math.Max(Tree.Bounds.Width - 2 * AppTheme.Space2, 220);
            _filter.Text = string.Empty;
            ApplyFilter();
            if (!_listed)
            {
                _ = ListAsync();
            }
        };
        _pickerFlyout.Opened += (_, _) => _filter.Focus();
        _picker.Flyout = _pickerFlyout;

        _list = RepositoryList();
        _list.Margin = new Thickness(AppTheme.Space1, 0);
        _list.SelectionChanged += (_, _) => OnPicked(_list);
        _listStatus = AppTheme.Secondary(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, IsVisible = false, Margin = new Thickness(AppTheme.Space3, 0, AppTheme.Space3, AppTheme.Space2) });
        var refresh = new IconButton(AppIcons.RefreshCw, nameof(Strings.Sidebar_Refresh));
        refresh.Click += (_, _) => _ = ListAsync();
        var heading = AppTheme.Secondary(new TextBlock { FontSize = 11, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        Loc.Bind(heading, TextBlock.TextProperty, nameof(Strings.GitHub_Repositories));
        var header = new DockPanel { Margin = new Thickness(AppTheme.Space3, 0, AppTheme.Space1, AppTheme.Space1), Height = 32 };
        DockPanel.SetDock(refresh, Dock.Right);
        header.Children.Add(refresh);
        header.Children.Add(heading);
        _chooseView = Docked(new StackPanel { Children = { header, _listStatus } }, _list);

        Tree.RepositoryTitle = _picker;
        _connectedView = new Panel { Children = { _chooseView, Tree } };

        Content = new Panel { Children = { _notConnectedView, _connectedView } };
        _session.Changed += OnSessionChanged;
        UpdatePicker();
        Show(connected: false);
    }

    /// <summary>The Markdown files of the repository shown, as the folder sidebar lists a folder's.</summary>
    public FolderSidebar Tree { get; }

    /// <summary>A repository was picked, to list its files; or the one last listed is opened again.</summary>
    public event EventHandler<GitHubRepositoryPick>? RepositoryPicked;

    /// <summary>The repository shown changed, or none is shown any more.</summary>
    public event EventHandler? ShownChanged;

    /// <summary>The repository whose files the panel lists, or <see langword="null"/> while it lists none.</summary>
    public GitHubRepository? ShownRepository => _showTree ? Tree.Repository : null;

    /// <summary>The panel asks for the settings' Connections page, to connect GitHub or manage the repositories it reaches.</summary>
    public event EventHandler? ConnectRequested;

    /// <summary>Whether the panel points to the settings to connect GitHub; for tests.</summary>
    internal bool ShowsNotConnected => _notConnectedView.IsVisible;

    /// <summary>Whether the panel lists the repositories to choose from; for tests.</summary>
    internal bool ShowsRepositories => _connectedView.IsVisible && _chooseView.IsVisible;

    /// <summary>Whether the panel lists a repository's files; for tests.</summary>
    internal bool ShowsTree => _connectedView.IsVisible && Tree.IsVisible;

    /// <summary>The repositories listed; for tests.</summary>
    internal IEnumerable<GitHubRepository> Repositories => _list.Items.OfType<GitHubRepository>();

    /// <summary>What the repository picker shows; for tests.</summary>
    internal string? PickerText => _pickerText.Text;

    /// <summary>The repositories the picker's list offers once filtered by <paramref name="text"/>; for tests.</summary>
    internal IEnumerable<GitHubRepository> Filter(string text)
    {
        _filter.Text = text;
        ApplyFilter();
        return _flyoutList.Items.OfType<GitHubRepository>();
    }

    /// <summary>Picks the repository at <paramref name="index"/> in the list, as a click does; for tests.</summary>
    internal void Pick(int index) => _list.SelectedIndex = index;

    /// <summary>The error the list shows, if any; for tests.</summary>
    internal string? Error => _listStatus.IsVisible ? _listStatus.Text : null;

    /// <summary>Brings the panel up to date as it is shown: the way to connect, the repositories, or the repository picked.</summary>
    public async Task ActivateAsync()
    {
        if (!await _session.IsSignedInAsync())
        {
            Show(connected: false);
            return;
        }
        Show(connected: true);
        if (!_listed)
        {
            await ListAsync();
        }
    }

    /// <summary>Lists the files of a branch of the repository, as <see cref="FolderSidebar.ShowRepository"/> does.</summary>
    public void ShowRepository(GitHubRepository repository, string branch, IReadOnlyList<string> branches, IReadOnlyList<FolderEntry> entries, bool truncated)
    {
        Tree.ShowRepository(repository, branch, branches, entries, truncated);
        _showTree = true;
        _restored = true;
        UpdatePicker();
        Show(connected: true);
        ShownChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        _session.Changed -= OnSessionChanged;
        Tree.Dispose();
    }

    private async Task ListAsync()
    {
        _list.ItemsSource = null;
        _listStatus.Text = Loc.T(nameof(Strings.GitHub_RepositoryLoading));
        _listStatus.IsVisible = true;
        try
        {
            _repositories = await _client().InstalledRepositoriesAsync(CancellationToken.None);
            _list.ItemsSource = _repositories;
            ApplyFilter();
            _listed = true;
            _listStatus.Text = Loc.T(nameof(Strings.GitHub_RepositoryNone));
            _listStatus.IsVisible = _repositories.Count == 0;
            Restore();
        }
        catch (GitHubException ex)
        {
            _listStatus.Text = ex.Message;
        }
    }

    /// <summary>Opens the repository and branch last listed again, once, when the app still reaches it.</summary>
    private void Restore()
    {
        if (_restored || _showTree)
        {
            return;
        }
        _restored = true;
        if (_settings.LastGitHubRepository is not { } last)
        {
            return;
        }
        if (_repositories.FirstOrDefault(r => string.Equals(r.FullName, last, StringComparison.OrdinalIgnoreCase)) is { } repository)
        {
            RepositoryPicked?.Invoke(this, new GitHubRepositoryPick(repository, _settings.LastGitHubBranch));
        }
        else
        {
            // The app no longer reaches the repository, so it is not offered again.
            _settings.LastGitHubRepository = null;
            _settings.LastGitHubBranch = null;
        }
    }

    private void ApplyFilter()
    {
        var text = _filter.Text?.Trim() ?? string.Empty;
        _picking = true;
        _flyoutList.ItemsSource = text.Length == 0
            ? _repositories
            : [.. _repositories.Where(r => r.FullName.Contains(text, StringComparison.OrdinalIgnoreCase))];
        _flyoutList.SelectedItem = Tree.Repository is { } shown ? _repositories.FirstOrDefault(r => r.FullName == shown.FullName) : null;
        _picking = false;
    }

    private void OnPicked(ListBox list)
    {
        if (_picking || list.SelectedItem is not GitHubRepository repository)
        {
            return;
        }
        _pickerFlyout.Hide();
        _picking = true;
        list.SelectedItem = null;
        _picking = false;
        if (Tree.Repository is { } shown && string.Equals(shown.FullName, repository.FullName, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }
        RepositoryPicked?.Invoke(this, new GitHubRepositoryPick(repository, null));
    }

    private void OnSessionChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(() =>
    {
        // A new connection may reach other repositories, and a disconnected one reaches none.
        _listed = false;
        _showTree = false;
        _repositories = [];
        _list.ItemsSource = null;
        UpdatePicker();
        ShownChanged?.Invoke(this, EventArgs.Empty);
        _ = ActivateAsync();
    });

    private void UpdatePicker()
    {
        if (_showTree && Tree.Repository is { } repository)
        {
            _pickerText.Text = repository.Name;
            ToolTip.SetTip(_picker, repository.FullName);
            return;
        }
        _pickerText.Text = Loc.T(nameof(Strings.GitHub_PickRepository));
        ToolTip.SetTip(_picker, null);
    }

    private void Show(bool connected)
    {
        _notConnectedView.IsVisible = !connected;
        _connectedView.IsVisible = connected;
        Tree.IsVisible = _showTree && Tree.Repository is not null;
        _chooseView.IsVisible = !Tree.IsVisible;
    }

    private static ListBox RepositoryList() => new()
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

    private static DockPanel Docked(Control top, Control fill)
    {
        var panel = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        panel.Children.Add(top);
        panel.Children.Add(fill);
        return panel;
    }
}
