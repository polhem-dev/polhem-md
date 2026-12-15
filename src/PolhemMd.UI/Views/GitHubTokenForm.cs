using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.GitHub;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// Connects GitHub with a fine-grained personal access token the user pastes, where the device flow cannot run, as in
/// a browser (polhem-dev/polhem-md#243). The token is checked with GitHub before it is kept.
/// </summary>
internal sealed class GitHubTokenForm : UserControl
{
    private readonly GitHubSession _session;
    private readonly Func<GitHubClient> _client;
    private readonly TextBox _token;
    private readonly Button _connect;
    private readonly TextBlock _error;

    /// <param name="session">The sign-in the token is kept in.</param>
    /// <param name="client">The client that asks GitHub whose token it is.</param>
    /// <param name="brief">Whether to say only what the token needs, where the settings say the rest.</param>
    public GitHubTokenForm(GitHubSession session, Func<GitHubClient> client, bool brief)
    {
        _session = session;
        _client = client;
        var hint = LocBindings.Bind(
            new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap },
            TextBlock.TextProperty,
            brief ? nameof(Strings.GitHub_TokenHintShort) : nameof(Strings.GitHub_TokenHint));
        var create = LocBindings.Bind(new Button { HorizontalAlignment = HorizontalAlignment.Left }, ContentProperty, nameof(Strings.GitHub_TokenCreate));
        create.Click += (_, _) => _ = TopLevel.GetTopLevel(this)?.Launcher.LaunchUriAsync(GitHubApp.NewTokenPage);
        _token = new TextBox { PasswordChar = '•', PlaceholderText = "github_pat_…" };
        _token.KeyDown += (sender, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                _ = ConnectAsync();
            }
        };
        _connect = LocBindings.Bind(new Button(), ContentProperty, nameof(Strings.GitHub_TokenConnect));
        _connect.Classes.Add("accent");
        _connect.Click += (_, _) => _ = ConnectAsync();
        var row = new DockPanel();
        DockPanel.SetDock(_connect, Dock.Right);
        _connect.Margin = new Avalonia.Thickness(AppTheme.Space2, 0, 0, 0);
        row.Children.Add(_connect);
        row.Children.Add(_token);
        _error = AppTheme.Bind(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, IsVisible = false }, TextBlock.ForegroundProperty, AppTheme.ErrorText);
        var panel = new StackPanel { Spacing = AppTheme.Space2, Children = { hint, create, row, _error } };
        if (!brief)
        {
            panel.Children.Add(LocBindings.Bind(AppTheme.Secondary(new TextBlock { FontSize = 11, TextWrapping = TextWrapping.Wrap }), TextBlock.TextProperty, nameof(Strings.GitHub_TokenKept)));
        }
        Content = panel;
    }

    /// <summary>Raised once a token was checked and kept.</summary>
    public event EventHandler? Connected;

    /// <summary>The box the token is pasted in; for tests.</summary>
    internal TextBox Token => _token;

    /// <summary>Why the token was not taken, if it was not; for tests.</summary>
    internal string? Error => _error.IsVisible ? _error.Text : null;

    /// <summary>Checks the token with GitHub and keeps it, as the Connect button does.</summary>
    internal async Task ConnectAsync()
    {
        var token = _token.Text?.Trim() ?? string.Empty;
        if (token.Length == 0 || !_connect.IsEnabled)
        {
            return;
        }
        _connect.IsEnabled = false;
        _error.IsVisible = false;
        try
        {
            await _client().TokenLoginAsync(token, CancellationToken.None);
            // A personal access token neither expires on a schedule the app is told of nor refreshes: GitHub refusing
            // it later signs the user out, as for any other token.
            await _session.SignedInAsync(new GitHubToken(token, null, null, null));
            _token.Text = string.Empty;
            Connected?.Invoke(this, EventArgs.Empty);
        }
        catch (GitHubException ex)
        {
            _error.Text = Loc.F(nameof(Strings.GitHub_TokenRefused), ex.Message);
            _error.IsVisible = true;
        }
        finally
        {
            _connect.IsEnabled = true;
        }
    }
}
