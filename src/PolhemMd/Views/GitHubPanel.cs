using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PolhemMd.Folders;
using PolhemMd.GitHub;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The sidebar's GitHub panel. Signed out, it signs in with GitHub's device code; signed in, it lists the repositories
/// the app is installed on; with a repository picked, it lists the Markdown files of a branch.
/// </summary>
internal sealed class GitHubPanel : UserControl, IDisposable
{
    private readonly GitHubSession _session;
    private readonly Func<GitHubClient> _client;
    private readonly Control _signInView;
    private readonly Control _repositoriesView;
    private readonly Control _treeView;
    private readonly Button _signIn;
    private readonly Control _code;
    private readonly SelectableTextBlock _codeText;
    private readonly Button _openGitHub;
    private readonly TextBlock _waiting;
    private readonly TextBlock _signInError;
    private readonly ListBox _list;
    private readonly TextBlock _listStatus;
    private CancellationTokenSource? _signingIn;
    private bool _listed;
    private bool _showTree;

    public GitHubPanel(GitHubSession session, Func<GitHubClient> client)
    {
        _session = session;
        _client = client;
        Tree = new FolderSidebar();

        _signIn = Loc.Bind(new Button { HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center }, ContentProperty, nameof(Strings.GitHub_SignIn));
        _signIn.Classes.Add("accent");
        _signIn.Click += (_, _) => _ = SignInAsync();
        _codeText = new SelectableTextBlock { FontSize = 22, FontWeight = FontWeight.SemiBold, FontFamily = AppFonts.Code, HorizontalAlignment = HorizontalAlignment.Center };
        _openGitHub = Loc.Bind(new Button { HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center }, ContentProperty, nameof(Strings.GitHub_SignInOpen));
        _openGitHub.Classes.Add("accent");
        _waiting = Loc.Bind(AppTheme.Secondary(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, IsVisible = false }), TextBlock.TextProperty, nameof(Strings.GitHub_SignInWaiting));
        var cancel = Loc.Bind(new Button { HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center }, ContentProperty, nameof(Strings.Action_Cancel));
        cancel.Click += (_, _) => _signingIn?.Cancel();
        _code = new StackPanel { Spacing = AppTheme.Space2, IsVisible = false, Children = { _codeText, _openGitHub, _waiting, cancel } };
        _signInError = AppTheme.Bind(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, IsVisible = false }, TextBlock.ForegroundProperty, AppTheme.ErrorText);
        _signInView = new ScrollViewer
        {
            Content = new StackPanel
            {
                Spacing = AppTheme.Space3,
                Margin = new Thickness(AppTheme.Space3),
                Children =
                {
                    Heading(),
                    Loc.Bind(AppTheme.Secondary(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap }), TextBlock.TextProperty, nameof(Strings.GitHub_PanelHint)),
                    _signIn,
                    _code,
                    _signInError,
                },
            },
        };

        _list = new ListBox
        {
            FontSize = 13,
            Margin = new Thickness(AppTheme.Space1, 0),
            ItemTemplate = new FuncDataTemplate<GitHubRepository>((repository, _) => new TextBlock { Text = repository?.FullName, TextTrimming = TextTrimming.CharacterEllipsis }),
        };
        _list.SelectionChanged += (_, _) =>
        {
            if (_list.SelectedItem is GitHubRepository repository)
            {
                RepositoryPicked?.Invoke(this, repository);
            }
        };
        _listStatus = AppTheme.Secondary(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, IsVisible = false, Margin = new Thickness(AppTheme.Space3, 0, AppTheme.Space3, AppTheme.Space2) });
        var refresh = new IconButton(AppIcons.RefreshCw, nameof(Strings.Sidebar_Refresh));
        refresh.Click += (_, _) => _ = ListAsync();
        var header = new DockPanel { Margin = new Thickness(AppTheme.Space3, AppTheme.Space1, AppTheme.Space1, AppTheme.Space1), Height = 32 };
        DockPanel.SetDock(refresh, Dock.Right);
        header.Children.Add(refresh);
        header.Children.Add(Heading());
        var install = Loc.Bind(new Button { HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, FontSize = 12 }, ContentProperty, nameof(Strings.GitHub_RepositoryInstall));
        install.Click += (_, _) => _ = TopLevel.GetTopLevel(this)?.Launcher.LaunchUriAsync(GitHubApp.InstallPage);
        var repositoriesTop = new StackPanel
        {
            Children =
            {
                header,
                Loc.Bind(AppTheme.Secondary(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(AppTheme.Space3, 0, AppTheme.Space3, AppTheme.Space2) }), TextBlock.TextProperty, nameof(Strings.GitHub_RepositoryHint)),
                _listStatus,
            },
        };
        var repositoriesBottom = new StackPanel { Spacing = AppTheme.Space1, Margin = new Thickness(AppTheme.Space2), Children = { install, SignOutButton() } };
        _repositoriesView = Docked(repositoriesTop, repositoriesBottom, _list);

        var back = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Margin = new Thickness(AppTheme.Space1, AppTheme.Space1, AppTheme.Space1, 0),
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = AppTheme.Space2,
                Children =
                {
                    new IconGlyph(AppIcons.ArrowLeft, 14) { VerticalAlignment = VerticalAlignment.Center },
                    Loc.Bind(new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center }, TextBlock.TextProperty, nameof(Strings.GitHub_AllRepositories)),
                },
            },
        };
        back.Click += (_, _) => ShowRepositories();
        _treeView = Docked(back, new StackPanel { Margin = new Thickness(AppTheme.Space2), Children = { SignOutButton() } }, Tree);

        Content = new Panel { Children = { _signInView, _repositoriesView, _treeView } };
        _session.Changed += OnSessionChanged;
        Show(_signInView);
    }

    /// <summary>The Markdown files of the repository shown, as the folder sidebar lists a folder's.</summary>
    public FolderSidebar Tree { get; }

    /// <summary>A repository was picked from the list, to list its files.</summary>
    public event EventHandler<GitHubRepository>? RepositoryPicked;

    /// <summary>Sign Out was clicked.</summary>
    public event EventHandler? SignOutRequested;

    /// <summary>Whether the panel asks the user to sign in; for tests.</summary>
    internal bool ShowsSignIn => _signInView.IsVisible;

    /// <summary>Whether the panel lists the repositories; for tests.</summary>
    internal bool ShowsRepositories => _repositoriesView.IsVisible;

    /// <summary>Whether the panel lists a repository's files; for tests.</summary>
    internal bool ShowsTree => _treeView.IsVisible;

    /// <summary>The repositories listed; for tests.</summary>
    internal IEnumerable<GitHubRepository> Repositories => _list.Items.OfType<GitHubRepository>();

    /// <summary>Picks the repository at <paramref name="index"/> in the list, as a click does; for tests.</summary>
    internal void Pick(int index) => _list.SelectedIndex = index;

    /// <summary>The device code shown while signing in; for tests.</summary>
    internal string? Code => _code.IsVisible ? _codeText.Text : null;

    /// <summary>The error the sign-in or the list shows, if any; for tests.</summary>
    internal string? Error
    {
        get
        {
            if (_signInError.IsVisible)
            {
                return _signInError.Text;
            }
            return _listStatus.IsVisible ? _listStatus.Text : null;
        }
    }

    /// <summary>Brings the panel up to date as it is shown: signing in, the repositories, or the repository picked.</summary>
    public async Task ActivateAsync()
    {
        if (!await _session.IsSignedInAsync())
        {
            Show(_signInView);
            return;
        }
        if (_showTree && Tree.Repository is not null)
        {
            Show(_treeView);
            return;
        }
        Show(_repositoriesView);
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
        Show(_treeView);
    }

    /// <summary>Goes back from a repository's files to the list of repositories.</summary>
    internal void ShowRepositories()
    {
        _showTree = false;
        _list.SelectedItem = null;
        Show(_repositoriesView);
        if (!_listed)
        {
            _ = ListAsync();
        }
    }

    /// <summary>Starts signing in, as the Sign In button does; returns once signed in, or once it ended otherwise.</summary>
    internal async Task SignInAsync()
    {
        if (_signingIn is { } earlier)
        {
            await earlier.CancelAsync();
        }
        using var cancel = new CancellationTokenSource();
        _signingIn = cancel;
        _signIn.IsVisible = false;
        _signInError.IsVisible = false;
        _codeText.Text = "…";
        _waiting.IsVisible = false;
        _openGitHub.IsEnabled = false;
        _code.IsVisible = true;
        try
        {
            var device = await _session.SignIn.StartAsync(cancel.Token);
            _codeText.Text = device.UserCode;
            _openGitHub.IsEnabled = true;
            void Open(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => _ = OpenGitHubAsync(device);
            _openGitHub.Click += Open;
            try
            {
                var token = await _session.SignIn.WaitAsync(device, cancel.Token);
                await _session.SignedInAsync(token);
            }
            finally
            {
                _openGitHub.Click -= Open;
            }
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            // The user cancelled the sign-in.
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
            _code.IsVisible = false;
            _signIn.IsVisible = true;
        }
    }

    public void Dispose()
    {
        _session.Changed -= OnSessionChanged;
        _signingIn?.Cancel();
        Tree.Dispose();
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

    private async Task ListAsync()
    {
        _list.ItemsSource = null;
        _listStatus.Text = Loc.T(nameof(Strings.GitHub_RepositoryLoading));
        _listStatus.IsVisible = true;
        try
        {
            var repositories = await _client().InstalledRepositoriesAsync(CancellationToken.None);
            _list.ItemsSource = repositories;
            _listed = true;
            _listStatus.Text = Loc.T(nameof(Strings.GitHub_RepositoryNone));
            _listStatus.IsVisible = repositories.Count == 0;
        }
        catch (GitHubException ex)
        {
            _listStatus.Text = ex.Message;
        }
    }

    private void OnSessionChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(() =>
    {
        // A new sign-in may see other repositories, and a sign-out sees none.
        _listed = false;
        _showTree = false;
        _list.ItemsSource = null;
        _ = ActivateAsync();
    });

    private void Show(Control view)
    {
        _signInView.IsVisible = view == _signInView;
        _repositoriesView.IsVisible = view == _repositoriesView;
        _treeView.IsVisible = view == _treeView;
    }

    private Button SignOutButton()
    {
        var button = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            FontSize = 12,
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = AppTheme.Space2,
                Children =
                {
                    new IconGlyph(AppIcons.LogOut, 14) { VerticalAlignment = VerticalAlignment.Center },
                    Loc.Bind(new TextBlock { VerticalAlignment = VerticalAlignment.Center }, TextBlock.TextProperty, nameof(Strings.GitHub_SignOut)),
                },
            },
        };
        button.Click += (_, _) => SignOutRequested?.Invoke(this, EventArgs.Empty);
        return button;
    }

    private static TextBlock Heading() => AppTheme.Secondary(new TextBlock
    {
        Text = "GitHub",
        FontSize = 11,
        FontWeight = FontWeight.SemiBold,
        VerticalAlignment = VerticalAlignment.Center,
    });

    private static DockPanel Docked(Control top, Control bottom, Control fill)
    {
        var panel = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(bottom, Dock.Bottom);
        panel.Children.Add(top);
        panel.Children.Add(bottom);
        panel.Children.Add(fill);
        return panel;
    }
}
