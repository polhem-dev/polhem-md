using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PolhemMd.Documents;
using PolhemMd.Folders;
using PolhemMd.GitHub;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The explorer of a window's workspace: the Markdown files under a folder, read again whenever something in the folder
/// changes; or those of a branch of a GitHub repository, read again when asked.
/// </summary>
internal sealed class FolderSidebar : UserControl, IDisposable
{
    private readonly TextBlock _title;
    private readonly IconGlyph _kind;
    private readonly Control _header;
    private readonly StackPanel _actions;
    private readonly TextBox _newFileName;
    private readonly TextBlock _newFileError;
    private readonly Control _newFilePanel;
    private readonly TreeView _tree;
    private readonly Panel _empty;
    private readonly IconButton _newFile;
    private readonly TextBlock _truncated;
    private readonly Button _branchPicker;
    private readonly TextBlock _branchText;
    private readonly Flyout _branchFlyout;
    private readonly TextBox _branchFilter;
    private readonly ListBox _branchList;
    private bool _pickingBranch;
    private readonly HashSet<string> _expanded = new(StringComparer.Ordinal);
    private readonly List<string> _included = [];
    private FileChangeWatcher? _watcher;
    private string? _folder;
    private string? _highlighted;
    private bool _selectingFromCode;
    private bool _rightButtonDown;

    // Whether the click that picks a file holds the command key, which opens the file in a new tab.
    private bool _commandDown;
    private GitHubRepository? _repository;
    private string? _branch;

    public FolderSidebar()
    {
        _title = AppTheme.Secondary(new TextBlock
        {
            FontSize = 11,
            FontWeight = FontWeight.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        _newFile = new IconButton(AppIcons.FilePlus, nameof(Strings.Sidebar_NewFile));
        _newFile.Click += (_, _) => BeginNewFile();
        var refresh = new IconButton(AppIcons.RefreshCw, nameof(Strings.Sidebar_Refresh));
        refresh.Click += (_, _) => RequestRefresh();
        var collapse = Loc.Bind(new MenuItem { Icon = new IconGlyph(AppIcons.ChevronsDownUp, 14) }, HeaderedSelectingItemsControl.HeaderProperty, nameof(Strings.Sidebar_Collapse));
        collapse.Click += (_, _) => CollapseAll();
        var close = Loc.Bind(new MenuItem { Icon = new IconGlyph(AppIcons.X, 14) }, HeaderedSelectingItemsControl.HeaderProperty, nameof(Strings.Workspace_Close));
        close.Click += (_, _) => CloseWorkspaceRequested?.Invoke(this, EventArgs.Empty);
        var more = new IconButton(AppIcons.Ellipsis, nameof(Strings.Sidebar_More))
        {
            Flyout = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedRight, Items = { collapse, new Separator(), close } },
        };
        // The actions show while the pointer is over the sidebar, so the header is only the workspace's name otherwise.
        _actions = new StackPanel { Orientation = Orientation.Horizontal, Opacity = 0, Children = { _newFile, refresh, more } };
        var header = new DockPanel { Margin = new Thickness(AppTheme.Space3, AppTheme.Space1, AppTheme.Space1, AppTheme.Space1), Height = 32 };
        DockPanel.SetDock(_actions, Dock.Right);
        header.Children.Add(_actions);
        _kind = AppTheme.Bind(new IconGlyph(AppIcons.Folder, 13) { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, AppTheme.Space1 + 2, 0) }, TextElement.ForegroundProperty, AppTheme.SecondaryText);
        DockPanel.SetDock(_kind, Dock.Left);
        header.Children.Add(_kind);
        header.Children.Add(_title);
        _header = header;
        PropertyChanged += (_, e) =>
        {
            if (e.Property == IsPointerOverProperty || e.Property == IsKeyboardFocusWithinProperty)
            {
                _actions.Opacity = IsPointerOver || _actions.IsKeyboardFocusWithin ? 1 : 0;
            }
        };

        _branchText = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        var branchGlyph = AppTheme.Bind(new IconGlyph(AppIcons.GitBranch, 13) { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, AppTheme.Space1 + 2, 0) }, TextElement.ForegroundProperty, AppTheme.SecondaryText);
        var branchChevron = AppTheme.Bind(new IconGlyph(AppIcons.ChevronDown, 12) { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(AppTheme.Space1, 0, 0, 0) }, TextElement.ForegroundProperty, AppTheme.SecondaryText);
        var branchContent = new DockPanel();
        DockPanel.SetDock(branchGlyph, Dock.Left);
        branchContent.Children.Add(branchGlyph);
        DockPanel.SetDock(branchChevron, Dock.Right);
        branchContent.Children.Add(branchChevron);
        branchContent.Children.Add(_branchText);
        _branchFilter = Loc.Bind(new TextBox { FontSize = 12 }, TextBox.PlaceholderTextProperty, nameof(Strings.Branch_Filter));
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
        _branchPicker = new Button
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
        Loc.Bind(_branchPicker, ToolTip.TipProperty, nameof(Strings.GitHub_SwitchBranch));
        Loc.Bind(_branchPicker, Avalonia.Automation.AutomationProperties.NameProperty, nameof(Strings.GitHub_SwitchBranch));

        _truncated = Loc.Bind(
            AppTheme.Secondary(new TextBlock { FontSize = 11, TextWrapping = TextWrapping.Wrap, IsVisible = false, Margin = new Thickness(AppTheme.Space3, 0, AppTheme.Space3, AppTheme.Space2) }),
            TextBlock.TextProperty,
            nameof(Strings.Sidebar_Truncated));

        _newFileName = Loc.Bind(new TextBox { FontSize = 12 }, TextBox.PlaceholderTextProperty, nameof(Strings.Sidebar_NewFilePlaceholder));
        _newFileName.KeyDown += OnNewFileKeyDown;
        _newFileName.LostFocus += (_, _) => EndNewFile();
        _newFileError = AppTheme.Bind(new TextBlock { FontSize = 11, TextWrapping = TextWrapping.Wrap, IsVisible = false }, TextBlock.ForegroundProperty, AppTheme.ErrorText);
        _newFilePanel = new StackPanel
        {
            Spacing = AppTheme.Space1,
            Margin = new Thickness(AppTheme.Space2, 0, AppTheme.Space2, AppTheme.Space2),
            IsVisible = false,
            Children = { _newFileName, _newFileError },
        };

        // The scroll bar is drawn over the list rather than beside it, so the list keeps the Fluent theme's
        // `ScrollBarSize` clear on the right, and long names end in an ellipsis there instead of scrolling sideways
        // under the bar.
        _tree = new TreeView
        {
            ItemTemplate = new FuncTreeDataTemplate<FolderEntry>(CreateItem, entry => entry.Children),
            Margin = new Thickness(AppTheme.Space1, 0),
            Padding = new Thickness(0, 0, AppTheme.Space4, 0),
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(_tree, ScrollBarVisibility.Disabled);
        // The chosen file gets a light accent tint, not the theme's strong accent fill.
        foreach (var state in new[] { string.Empty, "PointerOver", "Pressed" })
        {
            _tree.Resources["TreeViewItemBackgroundSelected" + state] = state == "Pressed" ? AppTheme.AccentTintPressed : AppTheme.AccentTint;
        }
        _tree.Resources["TreeViewItemMinHeight"] = 28.0;
        _tree.SelectionChanged += OnSelectionChanged;
        // The tree selects the item a right click lands on, but that click is for the item's menu, not for opening it.
        _tree.AddHandler(PointerPressedEvent, (_, e) =>
        {
            _rightButtonDown = e.GetCurrentPoint(_tree).Properties.IsRightButtonPressed;
            _commandDown = e.KeyModifiers.HasFlag(Shortcuts.CommandModifier());
        }, RoutingStrategies.Tunnel, handledEventsToo: true);
        _tree.AddHandler(PointerReleasedEvent, (_, _) =>
        {
            _rightButtonDown = false;
            _commandDown = false;
        }, RoutingStrategies.Tunnel, handledEventsToo: true);
        // The first click of a double click opened the file in the preview tab; the second keeps it there.
        _tree.DoubleTapped += (_, _) =>
        {
            if (_tree.SelectedItem is FolderEntry { IsDirectory: false } entry)
            {
                Activate(entry, inNewTab: true);
            }
        };
        _tree.ContainerPrepared += OnContainerPrepared;
        _tree.ContainerClearing += (_, e) =>
        {
            if (e.Container is TreeViewItem item)
            {
                item.PropertyChanged -= OnItemPropertyChanged;
            }
        };

        // The empty explorer's actions keep their words, so it is clear what to do first.
        var openButton = Loc.Bind(new Button { HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center }, ContentProperty, nameof(Strings.MenuItem_OpenFolder));
        openButton.Classes.Add("accent");
        openButton.Click += (_, _) => OpenFolderRequested?.Invoke(this, EventArgs.Empty);
        var openRepository = Loc.Bind(new Button { HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center }, ContentProperty, nameof(Strings.MenuItem_OpenGitHubRepository));
        openRepository.Click += (_, _) => OpenRepositoryRequested?.Invoke(this, EventArgs.Empty);
        var emptyIcon = AppTheme.Bind(new IconGlyph(AppIcons.FolderOpen, 32) { HorizontalAlignment = HorizontalAlignment.Center }, TextElement.ForegroundProperty, AppTheme.SecondaryText);
        _empty = new StackPanel
        {
            Spacing = AppTheme.Space2,
            Margin = new Thickness(AppTheme.Space4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                emptyIcon,
                Loc.Bind(new TextBlock { FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center }, TextBlock.TextProperty, nameof(Strings.Sidebar_NoWorkspace)),
                Loc.Bind(
                    AppTheme.Secondary(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center }),
                    TextBlock.TextProperty,
                    nameof(Strings.Sidebar_NoWorkspaceText)),
                new Border { Height = AppTheme.Space1 },
                openButton,
                openRepository,
            },
        };

        var root = new DockPanel();
        DockPanel.SetDock(_header, Dock.Top);
        root.Children.Add(_header);
        DockPanel.SetDock(_branchPicker, Dock.Top);
        root.Children.Add(_branchPicker);
        DockPanel.SetDock(_truncated, Dock.Top);
        root.Children.Add(_truncated);
        DockPanel.SetDock(_newFilePanel, Dock.Top);
        root.Children.Add(_newFilePanel);
        root.Children.Add(new Panel { Children = { _tree, _empty } });
        Content = root;
        ShowEmpty();
    }

    /// <summary>A Markdown file in the folder was picked.</summary>
    public event EventHandler<string>? FileActivated;

    /// <summary>A Markdown file in the repository was picked; the argument is its path in the repository.</summary>
    public event EventHandler<string>? RepositoryFileActivated;

    /// <summary>
    /// A Markdown file in the folder was picked with the command key held, double-clicked, or picked from its menu, to
    /// open in a tab of its own.
    /// </summary>
    public event EventHandler<string>? FileActivatedInNewTab;

    /// <summary>
    /// A Markdown file in the repository was picked to open in a tab of its own, as for
    /// <see cref="FileActivatedInNewTab"/>; the argument is its path in the repository.
    /// </summary>
    public event EventHandler<string>? RepositoryFileActivatedInNewTab;

    /// <summary>Refresh was asked for while the sidebar shows a repository, whose files are read again from GitHub.</summary>
    public event EventHandler? RepositoryRefreshRequested;

    /// <summary>Rounds a row of the list, and opens a folder's row as it was left.</summary>
    private void OnContainerPrepared(object? sender, ContainerPreparedEventArgs e)
    {
        if (e.Container is not TreeViewItem item)
        {
            return;
        }
        item.CornerRadius = AppTheme.SmallRadius;
        if (item.DataContext is FolderEntry { IsDirectory: true } entry)
        {
            item.IsExpanded = _expanded.Contains(entry.FullPath);
            item.PropertyChanged += OnItemPropertyChanged;
        }
    }

    public event EventHandler? OpenFolderRequested;

    /// <summary>A branch was picked in the explorer's branch picker, to switch the repository to.</summary>
    public event EventHandler<string>? BranchPicked;

    /// <summary>The empty explorer's Open GitHub Repository was clicked.</summary>
    public event EventHandler? OpenRepositoryRequested;

    /// <summary>Close Workspace was picked in the header's menu.</summary>
    public event EventHandler? CloseWorkspaceRequested;

    /// <summary>New File created a file, to be opened for writing in it.</summary>
    public event EventHandler<string>? FileCreated;

    /// <summary>The files the user included in the AI chat changed.</summary>
    public event EventHandler? IncludedChanged;

    public string? Folder => _folder;

    /// <summary>The folder's files as listed, or <see langword="null"/> when no folder is shown.</summary>
    public IReadOnlyList<FolderEntry>? Entries => _folder is null ? null : _tree.ItemsSource as IReadOnlyList<FolderEntry>;

    /// <summary>The folder shown, or its files, changed: another folder, a repository, or files added, removed or saved.</summary>
    public event EventHandler? FolderChanged;

    /// <summary>The GitHub repository shown, or <see langword="null"/> when the sidebar shows a folder or nothing.</summary>
    public GitHubRepository? Repository => _repository;

    /// <summary>The branch of <see cref="Repository"/> whose files are listed.</summary>
    public string? Branch => _branch;

    /// <summary>The branches of <see cref="Repository"/>, to switch to.</summary>
    public IReadOnlyList<string> Branches { get; private set; } = [];

    /// <summary>The workspace the explorer shows, or <see langword="null"/> when it shows none.</summary>
    public Workspaces.Workspace? Workspace
    {
        get
        {
            if (_folder is { } folder)
            {
                return new Workspaces.FolderWorkspace(folder);
            }
            return _repository is { } repository && _branch is { } branch ? new Workspaces.RepositoryWorkspace(repository, branch) : null;
        }
    }

    /// <summary>The files the user included in the AI chat, in the order they were included.</summary>
    public IReadOnlyList<string> IncludedFiles => _included;

    /// <summary>Includes a file in the AI chat, or takes it out.</summary>
    public void SetIncluded(string path, bool include)
    {
        var index = _included.FindIndex(p => AppSession.PathsEqual(p, path));
        if (include == index >= 0)
        {
            return;
        }
        if (include)
        {
            _included.Add(path);
        }
        else
        {
            _included.RemoveAt(index);
        }
        Refresh();
        IncludedChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ShowFolder(string folder)
    {
        _watcher?.Dispose();
        ClearIncluded();
        SetRepositoryMode(null, null, [], false);
        _folder = Path.GetFullPath(folder);
        _expanded.Clear();
        _title.Text = Path.GetFileName(Path.TrimEndingDirectorySeparator(_folder));
        _kind.Icon = AppIcons.Folder;
        ToolTip.SetTip(_title, _folder);
        Refresh();
        _watcher = FileChangeWatcher.ForFolder(_folder, () => Dispatcher.Post(Refresh));
    }

    /// <summary>
    /// Lists the Markdown files of a branch of a GitHub repository. Its files are not watched: Refresh asks for them to be
    /// read again. New File does not apply, since a file is only made on GitHub by a commit.
    /// </summary>
    /// <param name="repository">The repository.</param>
    /// <param name="branch">The branch listed.</param>
    /// <param name="branches">The repository's branches, to switch to.</param>
    /// <param name="entries">The branch's Markdown files, as <see cref="GitHubTree"/> builds them.</param>
    /// <param name="truncated">Whether GitHub listed only part of a very large repository.</param>
    public void ShowRepository(GitHubRepository repository, string branch, IReadOnlyList<string> branches, IReadOnlyList<FolderEntry> entries, bool truncated)
    {
        _watcher?.Dispose();
        _watcher = null;
        ClearIncluded();
        if (_repository is null || !string.Equals(_repository.FullName, repository.FullName, StringComparison.OrdinalIgnoreCase))
        {
            _expanded.Clear();
        }
        _folder = null;
        SetRepositoryMode(repository, branch, branches.Contains(branch, StringComparer.Ordinal) ? branches : [branch, .. branches], truncated);
        _title.Text = repository.FullName;
        _kind.Icon = AppIcons.GitHub;
        ToolTip.SetTip(_title, repository.FullName);
        _tree.ItemsSource = entries;
        _tree.IsVisible = true;
        _empty.IsVisible = false;
        _header.IsVisible = true;
        // The highlighted file may belong to another branch, so the window highlights it again for this one.
        _highlighted = null;
        FolderChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Shows no workspace any more: the explorer offers to open one.</summary>
    public void Close()
    {
        _watcher?.Dispose();
        _watcher = null;
        ClearIncluded();
        SetRepositoryMode(null, null, [], false);
        _folder = null;
        _highlighted = null;
        _expanded.Clear();
        _tree.ItemsSource = null;
        ShowEmpty();
        FolderChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Selects the file in the list, when it is there, without opening it again.</summary>
    public void Highlight(string? path)
    {
        _highlighted = path;
        if (path is null)
        {
            // A document from outside the workspace selects nothing.
            _selectingFromCode = true;
            _tree.SelectedItem = null;
            _selectingFromCode = false;
            return;
        }
        if (_tree.ItemsSource is not IReadOnlyList<FolderEntry> entries)
        {
            return;
        }
        var chain = FindChain(entries, path, _repository is null ? AppSession.PathsEqual : string.Equals);
        if (chain is null)
        {
            return;
        }
        foreach (var folder in chain.Where(e => e.IsDirectory))
        {
            _expanded.Add(folder.FullPath);
            if (_tree.TreeContainerFromItem(folder) is TreeViewItem item)
            {
                item.IsExpanded = true;
            }
        }
        _selectingFromCode = true;
        _tree.SelectedItem = chain[^1];
        _selectingFromCode = false;
    }

    public void Dispose()
    {
        _watcher?.Dispose();
        _watcher = null;
    }

    /// <summary>The path of the file selected in the list, for tests.</summary>
    internal string? SelectedPath => (_tree.SelectedItem as FolderEntry)?.FullPath;

    internal void Refresh()
    {
        if (_folder is null)
        {
            return;
        }
        if (!Directory.Exists(_folder))
        {
            _tree.ItemsSource = null;
            ShowEmpty();
            FolderChanged?.Invoke(this, EventArgs.Empty);
            return;
        }
        _tree.ItemsSource = FolderScanner.Scan(_folder);
        _tree.IsVisible = true;
        _empty.IsVisible = false;
        _header.IsVisible = true;
        Highlight(_highlighted);
        FolderChanged?.Invoke(this, EventArgs.Empty);
    }

    private DockPanel CreateItem(FolderEntry entry, INameScope _)
    {
        var name = new TextBlock
        {
            Text = entry.Name,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var icon = AppTheme.Bind(
            new IconGlyph(entry.IsDirectory ? AppIcons.Folder : AppIcons.FileText, 15) { Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center },
            TextElement.ForegroundProperty,
            AppTheme.SecondaryText);
        var item = new DockPanel { Background = Brushes.Transparent };
        DockPanel.SetDock(icon, Dock.Left);
        item.Children.Add(icon);
        if (!entry.IsDirectory)
        {
            var newTab = Loc.Bind(new MenuItem(), Avalonia.Controls.Primitives.HeaderedSelectingItemsControl.HeaderProperty, nameof(Strings.Sidebar_OpenInNewTab));
            newTab.Click += (_, _) => Activate(entry, inNewTab: true);
            item.ContextMenu = new ContextMenu { Items = { newTab } };
        }
        // Only a file on this computer can be included in the AI chat, which reads it from disk.
        if (!entry.IsDirectory && _repository is null)
        {
            var included = IsIncluded(entry.FullPath);
            var toggle = Loc.Bind(new MenuItem(), Avalonia.Controls.Primitives.HeaderedSelectingItemsControl.HeaderProperty, included ? nameof(Strings.Sidebar_Exclude) : nameof(Strings.Sidebar_Include));
            toggle.Click += (_, _) => SetIncluded(entry.FullPath, !included);
            item.ContextMenu!.Items.Add(toggle);
            if (included)
            {
                var tag = new IconGlyph(AppIcons.Sparkles, 12) { Margin = new Thickness(6, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center };
                TextElement.SetForeground(tag, AppTheme.AccentForeground);
                Loc.Bind(tag, ToolTip.TipProperty, nameof(Strings.Sidebar_IncludedTip));
                Loc.Bind(tag, Avalonia.Automation.AutomationProperties.NameProperty, nameof(Strings.Sidebar_Included));
                DockPanel.SetDock(tag, Dock.Right);
                item.Children.Add(tag);
            }
        }
        item.Children.Add(name);
        return item;
    }

    private void BeginNewFile()
    {
        if (_folder is null || _repository is not null)
        {
            return;
        }
        _newFileName.Text = string.Empty;
        _newFileError.IsVisible = false;
        _newFilePanel.IsVisible = true;
        Dispatcher.UIThread.Post(() => _newFileName.Focus(), DispatcherPriority.Loaded);
    }

    private void EndNewFile()
    {
        _newFilePanel.IsVisible = false;
        _newFileError.IsVisible = false;
    }

    private void OnNewFileKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            EndNewFile();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && _folder is not null)
        {
            e.Handled = true;
            var (path, error) = NewFile.Resolve(_folder, _newFileName.Text ?? string.Empty);
            if (path is not null)
            {
                try
                {
                    NewFile.Create(path);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    error = ex.Message;
                }
            }
            if (error is not null)
            {
                _newFileError.Text = error;
                _newFileError.IsVisible = true;
                return;
            }
            EndNewFile();
            Refresh();
            FileCreated?.Invoke(this, path!);
        }
    }

    /// <summary>Closes every folder in the list.</summary>
    internal void CollapseAll()
    {
        _expanded.Clear();
        foreach (var item in _tree.GetVisualDescendants().OfType<TreeViewItem>())
        {
            item.IsExpanded = false;
        }
    }

    /// <summary>Starts naming a new file, as the New File button does; for tests.</summary>
    internal void StartNewFile(string name)
    {
        BeginNewFile();
        _newFileName.Text = name;
    }

    /// <summary>Creates the file named in the box, as Enter does; for tests. Returns the error shown, if any.</summary>
    internal string? ConfirmNewFile()
    {
        var args = new KeyEventArgs { Key = Key.Enter, RoutedEvent = KeyDownEvent };
        OnNewFileKeyDown(_newFileName, args);
        return _newFileError.IsVisible ? _newFileError.Text : null;
    }

    private bool IsIncluded(string path) => _included.Exists(p => AppSession.PathsEqual(p, path));

    /// <summary>Selects the open document again, or nothing when it is not in the list.</summary>
    private void RestoreSelection()
    {
        _selectingFromCode = true;
        _tree.SelectedItem = null;
        _selectingFromCode = false;
        Highlight(_highlighted);
    }

    private void ShowEmpty()
    {
        _tree.IsVisible = false;
        _empty.IsVisible = true;
        _header.IsVisible = _folder is not null;
    }

    private void OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_rightButtonDown && !_selectingFromCode)
        {
            Dispatcher.Post(RestoreSelection);
            return;
        }
        if (!_selectingFromCode && _tree.SelectedItem is FolderEntry { IsDirectory: false } entry)
        {
            Activate(entry, _commandDown);
        }
    }

    private void Activate(FolderEntry entry, bool inNewTab)
    {
        var path = entry.FullPath;
        if (_repository is null && inNewTab)
        {
            FileActivatedInNewTab?.Invoke(this, path);
        }
        else if (_repository is null)
        {
            FileActivated?.Invoke(this, path);
        }
        else if (inNewTab)
        {
            RepositoryFileActivatedInNewTab?.Invoke(this, path);
        }
        else
        {
            RepositoryFileActivated?.Invoke(this, path);
        }
    }

    private void OnItemPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == TreeViewItem.IsExpandedProperty && sender is TreeViewItem { DataContext: FolderEntry entry } item)
        {
            if (item.IsExpanded)
            {
                _expanded.Add(entry.FullPath);
            }
            else
            {
                _expanded.Remove(entry.FullPath);
            }
        }
    }

    private void RequestRefresh()
    {
        if (_repository is not null)
        {
            RepositoryRefreshRequested?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            Refresh();
        }
    }

    private void ClearIncluded()
    {
        if (_included.Count > 0)
        {
            // The included files belong to the folder that was shown.
            _included.Clear();
            IncludedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void SetRepositoryMode(GitHubRepository? repository, string? branch, IReadOnlyList<string> branches, bool truncated)
    {
        _repository = repository;
        _branch = branch;
        _newFile.IsVisible = repository is null;
        _truncated.IsVisible = truncated;
        Branches = branches;
        _branchPicker.IsVisible = repository is not null;
        _branchText.Text = branch;
        ToolTip.SetTip(_branchText, branch);
        EndNewFile();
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

    private static List<FolderEntry>? FindChain(IReadOnlyList<FolderEntry> entries, string path, Func<string, string, bool> same)
    {
        foreach (var entry in entries)
        {
            if (same(entry.FullPath, path))
            {
                return [entry];
            }
            if (entry.IsDirectory && FindChain(entry.Children, path, same) is { } chain)
            {
                chain.Insert(0, entry);
                return chain;
            }
        }
        return null;
    }
}
