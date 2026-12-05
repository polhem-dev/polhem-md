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
/// The window's GitHub controls: the repository and its branch in the status bar, and Submit in the toolbar once the
/// document's GitHub file changed.
/// </summary>
internal sealed partial class DocumentWindow
{
    private Button _gitHubPlace = null!;
    private TextBlock _gitHubPlaceText = null!;
    private Button _gitHubBranch = null!;
    private TextBlock _gitHubBranchText = null!;
    private MenuFlyout _gitHubBranchMenu = null!;
    private Button _gitHubSubmit = null!;

    /// <summary>Whether the status bar shows a GitHub repository, the document's or the one listed; for tests.</summary>
    internal bool ShowsGitHubPlace => _gitHubPlace.IsVisible;

    /// <summary>What the status bar says of the repository; for tests.</summary>
    internal string? GitHubPlaceText => _gitHubPlace.IsVisible ? _gitHubPlaceText.Text : null;

    /// <summary>The branch the status bar offers to switch from, or <see langword="null"/> when it offers none; for tests.</summary>
    internal string? GitHubBranchText => _gitHubBranch.IsVisible ? _gitHubBranchText.Text : null;

    /// <summary>The branches the status bar's branch offers to switch to; for tests.</summary>
    internal IEnumerable<string> GitHubBranchChoices => _gitHubBranchMenu.Items.OfType<MenuItem>().Select(i => (string)i.Header!);

    /// <summary>Switches the repository listed to <paramref name="branch"/>, as its item in the branch menu does; for tests.</summary>
    internal Task SwitchBranchAsync(string branch) =>
        _gitHubPanel.ShownRepository is { } repository ? ListRepositoryAsync(repository, branch) : Task.CompletedTask;

    /// <summary>Whether the toolbar offers to submit the changes to GitHub; for tests.</summary>
    internal bool ShowsGitHubSubmit => _gitHubSubmit.IsVisible;


    /// <summary>The GitHub file the document is, when it was opened from a repository.</summary>
    private GitHubFile? CurrentGitHubFile => _active.Document.GitHub?.File;

    /// <summary>Disconnects GitHub, as the settings' Connections page does.</summary>
    public Task SignOutOfGitHubAsync() => _appSession.SignOutOfGitHubAsync(this);

    /// <summary>
    /// Creates the GitHub controls: at the left of the status bar the repository, opening it or the document's file on
    /// GitHub when clicked, and the branch listed, switching to another when clicked, as VS Code's status bar does; and
    /// Submit in the toolbar once a GitHub file changed.
    /// </summary>
    private void CreateGitHubControls()
    {
        _gitHubPlaceText = AppTheme.Secondary(new TextBlock { FontSize = 11, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        var glyph = new IconGlyph(AppIcons.GitHub, 12) { VerticalAlignment = VerticalAlignment.Center };
        AppTheme.Bind(glyph, TextElement.ForegroundProperty, AppTheme.SecondaryText);
        _gitHubPlace = new Button
        {
            IsVisible = false,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(AppTheme.Space1, 0),
            Margin = new Thickness(-AppTheme.Space1, 0, AppTheme.Space3, 0),
            VerticalAlignment = VerticalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = AppTheme.Space1, Children = { glyph, _gitHubPlaceText } },
        };
        Loc.Bind(_gitHubPlace, ToolTip.TipProperty, nameof(Strings.GitHub_OpenOnGitHub));
        _gitHubPlace.Click += (_, _) =>
        {
            if (CurrentGitHubFile is { } file)
            {
                _ = Launcher.LaunchUriAsync(file.WebAddress);
            }
            else if (_gitHubPanel.ShownRepository is { } repository)
            {
                _ = Launcher.LaunchUriAsync(new Uri(GitHubApp.Web, repository.FullName));
            }
        };

        _gitHubBranchText = AppTheme.Secondary(new TextBlock { FontSize = 11, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 200 });
        var branchGlyph = AppTheme.Bind(new IconGlyph(AppIcons.GitBranch, 12) { VerticalAlignment = VerticalAlignment.Center }, TextElement.ForegroundProperty, AppTheme.SecondaryText);
        _gitHubBranch = new Button
        {
            IsVisible = false,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(AppTheme.Space1, 0),
            Margin = new Thickness(-AppTheme.Space2, 0, AppTheme.Space3, 0),
            VerticalAlignment = VerticalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = AppTheme.Space1, Children = { branchGlyph, _gitHubBranchText } },
        };
        Loc.Bind(_gitHubBranch, ToolTip.TipProperty, nameof(Strings.GitHub_SwitchBranch));
        Loc.Bind(_gitHubBranch, Avalonia.Automation.AutomationProperties.NameProperty, nameof(Strings.GitHub_SwitchBranch));
        // A menu with no items does not open, so its items are kept up to date rather than made as it opens.
        _gitHubBranchMenu = new MenuFlyout { Placement = PlacementMode.TopEdgeAlignedLeft };
        _gitHubBranch.Flyout = _gitHubBranchMenu;
        _gitHubSubmit = Loc.Bind(new Button { IsVisible = false, VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(AppTheme.Space3, 2), FontSize = 12 }, ContentControl.ContentProperty, nameof(Strings.GitHub_Submit));
        _gitHubSubmit.Classes.Add("accent");
        _gitHubSubmit.Click += (_, _) => _ = _active.SubmitToGitHubAsync();
    }

    /// <summary>
    /// Shows the repository listed in the GitHub panel, or the one of the document's GitHub file, with the branch listed to
    /// switch from; and Submit once a GitHub file changed. The document's branch is named apart only when it is not the
    /// one listed.
    /// </summary>
    private void UpdateGitHubControls()
    {
        var file = CurrentGitHubFile;
        var listed = _gitHubPanel.ShownRepository;
        var branch = listed is null ? null : _gitHubPanel.Tree.Branch;
        _gitHubPlace.IsVisible = file is not null || listed is not null;
        _gitHubBranch.IsVisible = branch is not null;
        _gitHubBranchText.Text = branch;
        _gitHubBranchMenu.ItemsSource = BranchMenuItems();
        _gitHubSubmit.IsVisible = file is not null && _active.Document.IsDirty;
        _gitHubSubmit.IsEnabled = !_active.IsSubmitting;
        if (file is null)
        {
            _gitHubPlaceText.Text = listed?.FullName;
        }
        else
        {
            var sameAsListed = listed is not null
                && string.Equals(listed.FullName, file.FullName, StringComparison.OrdinalIgnoreCase)
                && branch == file.Branch;
            _gitHubPlaceText.Text = sameAsListed ? file.FullName : $"{file.FullName} · {file.Branch}";
        }
    }

    /// <summary>The branch menu's items: the branches of the repository listed, the one listed checked.</summary>
    private List<MenuItem> BranchMenuItems()
    {
        var tree = _gitHubPanel.Tree;
        if (_gitHubPanel.ShownRepository is not { } repository)
        {
            return [];
        }
        return [.. tree.Branches.Select(branch =>
        {
            var item = new MenuItem { Header = branch, ToggleType = MenuItemToggleType.Radio, IsChecked = branch == tree.Branch };
            item.Click += (_, _) =>
            {
                if (branch != tree.Branch)
                {
                    _ = ListRepositoryAsync(repository, branch);
                }
            };
            return item;
        })];
    }

}
