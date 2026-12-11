using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PolhemMd.Folders;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>The explorer's branch picker, which switches the GitHub repository shown to another of its branches.</summary>
internal sealed partial class FolderSidebar
{
    private TextBlock _branchText = null!;
    private Flyout _branchFlyout = null!;
    private TextBox _branchFilter = null!;
    private ListBox _branchList = null!;
    private bool _pickingBranch;

    /// <summary>A branch was picked in the explorer's branch picker, to switch the repository to.</summary>
    public event EventHandler<string>? BranchPicked;

    /// <summary>Creates the line under the repository's name that shows its branch and opens the branches to switch to.</summary>
    private Button CreateBranchPicker()
    {
        _branchText = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        var branchGlyph = AppTheme.Bind(new IconGlyph(AppIcons.GitBranch, 13) { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, AppTheme.Space1 + 2, 0) }, TextElement.ForegroundProperty, AppTheme.SecondaryText);
        var branchChevron = AppTheme.Bind(new IconGlyph(AppIcons.ChevronDown, 12) { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(AppTheme.Space1, 0, 0, 0) }, TextElement.ForegroundProperty, AppTheme.SecondaryText);
        var branchContent = new DockPanel();
        DockPanel.SetDock(branchGlyph, Dock.Left);
        branchContent.Children.Add(branchGlyph);
        DockPanel.SetDock(branchChevron, Dock.Right);
        branchContent.Children.Add(branchChevron);
        branchContent.Children.Add(_branchText);
        _branchFilter = LocBindings.Bind(new TextBox { FontSize = 12 }, TextBox.PlaceholderTextProperty, nameof(Strings.Branch_Filter));
        _branchFilter.TextChanged += (_, _) => FilterBranches();
        _branchList = new ListBox { FontSize = 13, MaxHeight = 280 };
        _branchList.SelectionChanged += (_, _) => OnBranchPicked();
        var branchFlyoutContent = new StackPanel { Spacing = AppTheme.Space1, Children = { _branchFilter, _branchList } };
        _branchFlyout = new Flyout { Placement = PlacementMode.BottomEdgeAlignedLeft, Content = branchFlyoutContent };
        _branchFlyout.Opening += (_, _) =>
        {
            branchFlyoutContent.Width = Math.Max(Bounds.Width - 2 * AppTheme.Space2, 200);
            _branchFilter.Text = string.Empty;
            FilterBranches();
        };
        _branchFlyout.Opened += (_, _) => _branchFilter.Focus();
        // The branch reads as a line under the repository's name, opening the branches to switch to.
        var picker = new Button
        {
            IsVisible = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(AppTheme.Space1, 2),
            Margin = new Thickness(AppTheme.Space2, 0, AppTheme.Space2, AppTheme.Space1),
            Content = branchContent,
            Flyout = _branchFlyout,
        };
        LocBindings.Bind(picker, ToolTip.TipProperty, nameof(Strings.GitHub_SwitchBranch));
        LocBindings.Bind(picker, Avalonia.Automation.AutomationProperties.NameProperty, nameof(Strings.GitHub_SwitchBranch));
        return picker;
    }

    /// <summary>The branch the explorer's picker shows, or <see langword="null"/> while it shows none; for tests.</summary>
    internal string? BranchPickerText => _branchPicker.IsVisible ? _branchText.Text : null;

    /// <summary>The branches the picker offers once filtered by <paramref name="text"/>; for tests.</summary>
    internal IEnumerable<string> FilterBranches(string text)
    {
        _branchFilter.Text = text;
        FilterBranches();
        return _branchList.Items.OfType<string>();
    }

    /// <summary>Picks the branch in the picker's list, as a click does; for tests.</summary>
    internal void PickBranch(string branch)
    {
        FilterBranches(string.Empty);
        _branchList.SelectedItem = branch;
    }

    private void FilterBranches()
    {
        var text = _branchFilter.Text?.Trim() ?? string.Empty;
        _pickingBranch = true;
        _branchList.ItemsSource = text.Length == 0 ? Branches : [.. Branches.Where(b => b.Contains(text, StringComparison.OrdinalIgnoreCase))];
        _branchList.SelectedItem = _branch;
        _pickingBranch = false;
    }

    private void OnBranchPicked()
    {
        if (_pickingBranch || _branchList.SelectedItem is not string branch)
        {
            return;
        }
        _branchFlyout.Hide();
        if (branch != _branch)
        {
            BranchPicked?.Invoke(this, branch);
        }
    }
}
