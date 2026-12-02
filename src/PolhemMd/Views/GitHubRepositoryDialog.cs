using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.GitHub;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// Lists the repositories the user installed the app on, to pick one to open, with a button that installs the app on
/// more of them and a refresh for when that is done.
/// </summary>
internal static class GitHubRepositoryDialog
{
    /// <summary>Shows the dialog and returns the repository picked, or <see langword="null"/> when cancelled.</summary>
    public static async Task<GitHubRepository?> ShowAsync(Window owner, GitHubClient client)
    {
        GitHubRepository? result = null;
        var dialog = new Window
        {
            Width = 460,
            Height = 440,
            CanResize = false,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        Loc.Bind(dialog, Window.TitleProperty, nameof(Strings.GitHub_RepositoryTitle));
        var list = new ListBox
        {
            ItemTemplate = new FuncDataTemplate<GitHubRepository>((repository, _) => new TextBlock { Text = repository?.FullName, TextTrimming = TextTrimming.CharacterEllipsis }),
        };
        var status = AppTheme.Secondary(new TextBlock { TextWrapping = TextWrapping.Wrap, IsVisible = false });
        var open = Loc.Bind(new Button { MinWidth = 84, IsDefault = true, IsEnabled = false, HorizontalContentAlignment = HorizontalAlignment.Center }, ContentControl.ContentProperty, nameof(Strings.GitHub_RepositoryOpen));
        open.Classes.Add("accent");
        var cancel = Loc.Bind(new Button { MinWidth = 84, IsCancel = true, HorizontalContentAlignment = HorizontalAlignment.Center }, ContentControl.ContentProperty, nameof(Strings.Action_Cancel));
        var install = Loc.Bind(new Button(), ContentControl.ContentProperty, nameof(Strings.GitHub_RepositoryInstall));
        var refresh = Loc.Bind(new Button(), ContentControl.ContentProperty, nameof(Strings.Sidebar_Refresh));

        async Task LoadAsync()
        {
            list.ItemsSource = null;
            status.Text = Loc.T(nameof(Strings.GitHub_RepositoryLoading));
            status.IsVisible = true;
            refresh.IsEnabled = false;
            try
            {
                var repositories = await client.InstalledRepositoriesAsync(CancellationToken.None);
                list.ItemsSource = repositories;
                status.IsVisible = repositories.Count == 0;
                status.Text = Loc.T(nameof(Strings.GitHub_RepositoryNone));
                if (repositories.Count > 0)
                {
                    list.SelectedIndex = 0;
                }
            }
            catch (GitHubException ex)
            {
                status.Text = ex.Failure == GitHubFailure.SignInNeeded ? Loc.T(nameof(Strings.GitHub_SignInAgain)) : ex.Message;
            }
            finally
            {
                refresh.IsEnabled = true;
            }
        }

        void Accept()
        {
            if (list.SelectedItem is GitHubRepository repository)
            {
                result = repository;
                dialog.Close();
            }
        }

        list.SelectionChanged += (_, _) => open.IsEnabled = list.SelectedItem is not null;
        list.DoubleTapped += (_, _) => Accept();
        open.Click += (_, _) => Accept();
        cancel.Click += (_, _) => dialog.Close();
        install.Click += (_, _) => _ = dialog.Launcher.LaunchUriAsync(GitHubApp.InstallPage);
        refresh.Click += (_, _) => _ = LoadAsync();
        dialog.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                dialog.Close();
            }
        };

        var buttons = new DockPanel { Margin = new Thickness(0, AppTheme.Space2, 0, 0) };
        var left = new StackPanel { Orientation = Orientation.Horizontal, Spacing = AppTheme.Space2, Children = { install, refresh } };
        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = AppTheme.Space2, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, open } };
        DockPanel.SetDock(left, Dock.Left);
        buttons.Children.Add(left);
        buttons.Children.Add(right);
        var header = new StackPanel
        {
            Spacing = AppTheme.Space2,
            Margin = new Thickness(0, 0, 0, AppTheme.Space2),
            Children =
            {
                Loc.Bind(new TextBlock { FontWeight = FontWeight.SemiBold, FontSize = 15 }, TextBlock.TextProperty, nameof(Strings.GitHub_RepositoryTitle)),
                Loc.Bind(AppTheme.Secondary(new TextBlock { TextWrapping = TextWrapping.Wrap }), TextBlock.TextProperty, nameof(Strings.GitHub_RepositoryHint)),
                status,
            },
        };
        var root = new DockPanel { Margin = new Thickness(AppTheme.Space4 + AppTheme.Space1) };
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(header);
        root.Children.Add(buttons);
        root.Children.Add(list);
        dialog.Content = root;
        dialog.Opened += (_, _) => _ = LoadAsync();
        await dialog.ShowDialog(owner);
        return result;
    }
}
