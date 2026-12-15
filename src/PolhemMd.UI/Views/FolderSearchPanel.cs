using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PolhemMd.Folders;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The sidebar panel that finds a text in the Markdown files of the folder open as the workspace
/// (polhem-dev/polhem-md#121), or in the window's open tabs (polhem-dev/polhem-md#137). Each search reads the files
/// again; the results are grouped by file, and choosing a match opens it.
/// </summary>
internal sealed partial class FolderSearchPanel : UserControl, IDisposable
{
    /// <summary>How long typing pauses before the search starts.</summary>
    private static readonly TimeSpan s_typingPause = TimeSpan.FromMilliseconds(300);

    private readonly Func<IReadOnlyDictionary<string, string>> _openTexts;
    private readonly Func<IReadOnlyList<SearchedTab>> _tabs;
    private readonly Button _scopeButton;
    private readonly IconGlyph _scopeIcon;
    private readonly TextBlock _scopeText;
    private readonly IconGlyph _scopeChevron;
    private readonly MenuFlyout _scopeMenu;
    private readonly TextBlock _hint;
    private readonly DispatcherTimer _tabsChanged;
    private readonly TextBox _field;
    private readonly IconToggleButton _matchCase;
    private readonly TextBlock _status;
    private readonly TreeView _tree;
    private readonly Control _results;
    private readonly DispatcherTimer _typing;
    private readonly ObservableCollection<ResultGroup> _groups = [];
    private readonly HashSet<string> _collapsed = new(StringComparer.Ordinal);
    private CancellationTokenSource? _cancel;
    private string? _folder;
    private IReadOnlyList<FolderEntry>? _entries;
    private Workspaces.Workspace? _workspace;
    private SearchScope _scope = SearchScope.Workspace;

    // The tabs the search running searches, by key, for the results to show where each is from.
    private IReadOnlyDictionary<string, SearchedTab>? _runTabs;
    private bool _reachedLimit;
    private bool _searching;

    // Whether the press that a tap ends already opened its match by selecting it, so the tap does not open it twice.
    private bool _openedOnPress;

    /// <param name="openTexts">
    /// The texts of the open files with changes not yet saved, by full path, which a search reads instead of the files.
    /// </param>
    /// <param name="tabs">The window's tabs as they are now, searched in <see cref="SearchScope.OpenTabs"/>.</param>
    public FolderSearchPanel(Func<IReadOnlyDictionary<string, string>> openTexts, Func<IReadOnlyList<SearchedTab>> tabs)
    {
        _openTexts = openTexts;
        _tabs = tabs;
        var title = LocBindings.Bind(
            AppTheme.Secondary(new TextBlock { FontSize = 11, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center }),
            TextBlock.TextProperty,
            nameof(Strings.Activity_Search));
        var header = new Border { Margin = new Thickness(AppTheme.Space3, AppTheme.Space1, AppTheme.Space1, AppTheme.Space1), Height = 32, Child = title };

        _matchCase = new IconToggleButton(AppIcons.CaseSensitive, nameof(Strings.Find_MatchCase))
        {
            Width = 24,
            Height = 24,
            Padding = new Thickness(0),
            Margin = new Thickness(0, 0, 2, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        _matchCase.Content = new IconGlyph(AppIcons.CaseSensitive, 15);
        _matchCase.IsCheckedChanged += (_, _) => Search();
        _field = LocBindings.Bind(new TextBox { FontSize = 12, InnerRightContent = _matchCase }, TextBox.PlaceholderTextProperty, nameof(Strings.Search_Field));
        LocBindings.Bind(_field, Avalonia.Automation.AutomationProperties.NameProperty, nameof(Strings.Search_Field));
        _field.TextChanged += (_, _) => OnTyped();
        _field.KeyDown += OnFieldKeyDown;
        _typing = new DispatcherTimer { Interval = s_typingPause };
        _typing.Tick += (_, _) => Search();

        _tabsChanged = new DispatcherTimer { Interval = s_typingPause };
        _tabsChanged.Tick += (_, _) =>
        {
            _tabsChanged.Stop();
            Run(replaceAtEnd: true);
        };

        // The line under the field names what is searched, and is the menu that changes it.
        _scopeIcon = AppTheme.Bind(new IconGlyph(AppIcons.Folder, 12) { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, AppTheme.Space1 + 2, 0) }, TextElement.ForegroundProperty, AppTheme.SecondaryText);
        _scopeText = AppTheme.Secondary(new TextBlock { FontSize = 11, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        _scopeChevron = AppTheme.Bind(new IconGlyph(AppIcons.ChevronDown, 11) { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(AppTheme.Space1, 0, 0, 0) }, TextElement.ForegroundProperty, AppTheme.SecondaryText);
        var scopeContent = new DockPanel();
        DockPanel.SetDock(_scopeIcon, Dock.Left);
        scopeContent.Children.Add(_scopeIcon);
        DockPanel.SetDock(_scopeChevron, Dock.Right);
        scopeContent.Children.Add(_scopeChevron);
        scopeContent.Children.Add(_scopeText);
        _scopeMenu = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedLeft };
        _scopeButton = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(AppTheme.Space1, 2),
            Margin = new Thickness(-AppTheme.Space1, AppTheme.Space1, 0, 0),
            Content = scopeContent,
        };
        LocBindings.Bind(_scopeButton, Avalonia.Automation.AutomationProperties.NameProperty, nameof(Strings.Search_Scope));
        _hint = AppTheme.Secondary(new TextBlock { FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(AppTheme.Space3, AppTheme.Space2, AppTheme.Space3, AppTheme.Space3), IsVisible = false });

        _status = AppTheme.Secondary(new TextBlock { FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(AppTheme.Space1, AppTheme.Space2, AppTheme.Space1, 0), IsVisible = false });

        // As in the folder sidebar, the scroll bar is drawn over the list, so long lines end in an ellipsis.
        _tree = new TreeView
        {
            ItemsSource = _groups,
            ItemTemplate = new FuncTreeDataTemplate<object>(CreateItem, item => item is ResultGroup group ? group.Lines : []),
            Margin = new Thickness(AppTheme.Space1, AppTheme.Space1, AppTheme.Space1, 0),
            Padding = new Thickness(0, 0, AppTheme.Space4, 0),
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(_tree, ScrollBarVisibility.Disabled);
        foreach (var state in new[] { string.Empty, "PointerOver", "Pressed" })
        {
            _tree.Resources["TreeViewItemBackgroundSelected" + state] = state == "Pressed" ? AppTheme.AccentTintPressed : AppTheme.AccentTint;
        }
        _tree.Resources["TreeViewItemMinHeight"] = 24.0;
        _tree.ContainerPrepared += OnContainerPrepared;
        _tree.ContainerClearing += (_, e) =>
        {
            if (e.Container is TreeViewItem item)
            {
                item.PropertyChanged -= OnItemPropertyChanged;
            }
        };
        _tree.SelectionChanged += OnSelectionChanged;
        _tree.AddHandler(PointerPressedEvent, (_, _) => _openedOnPress = false, RoutingStrategies.Tunnel, handledEventsToo: true);
        _tree.Tapped += (_, _) =>
        {
            if (!_openedOnPress && _tree.SelectedItem is ResultLine line)
            {
                Open(line);
            }
        };
        _tree.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && _tree.SelectedItem is ResultLine line)
            {
                Open(line);
                e.Handled = true;
            }
        };

        var fieldArea = new StackPanel { Margin = new Thickness(AppTheme.Space2, 0), Children = { _field, _scopeButton, _status } };
        var results = new DockPanel();
        DockPanel.SetDock(fieldArea, Dock.Top);
        results.Children.Add(fieldArea);
        DockPanel.SetDock(_hint, Dock.Bottom);
        results.Children.Add(_hint);
        results.Children.Add(_tree);
        _results = results;

        var root = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);
        root.Children.Add(_results);
        Content = root;
        Loc.Follow(this, () =>
        {
            ShowScope();
            ShowStatus();
        });
        ShowScope();
    }

    /// <summary>A match was chosen, to be opened as a click in the sidebar opens a file.</summary>
    public event EventHandler<FolderSearchHit>? MatchChosen;

    /// <summary>The text in the field.</summary>
    public string Query => _field.Text ?? string.Empty;

    /// <summary>Whether the search matches case.</summary>
    public bool MatchCase
    {
        get => _matchCase.IsChecked == true;
        set => _matchCase.IsChecked = value;
    }

    /// <summary>The files with matches the panel lists, in its order; for tests.</summary>
    internal IReadOnlyList<FolderSearchFile> Results() => [.. _groups.Select(g => g.File)];

    /// <summary>What the panel says under the field, or <see langword="null"/> when it says nothing; for tests.</summary>
    internal string? Status => _status.IsVisible ? _status.Text : null;

    /// <summary>What the panel searches: the workspace while one is open and searchable, else the open tabs.</summary>
    public SearchScope Scope =>
        _scope == SearchScope.Workspace && IsSearchable ? SearchScope.Workspace : SearchScope.OpenTabs;

    /// <summary>Whether the workspace's files can be searched: a folder's, or a Drive folder's when there is a reader for them.</summary>
    private bool IsSearchable =>
        _entries is not null && (_workspace is Workspaces.FolderWorkspace || (_workspace is Workspaces.DriveWorkspace && DriveReader is not null));

    /// <summary>What the scope line says; for tests.</summary>
    internal string? ScopeText => _scopeText.Text;

    /// <summary>Whether the scope line offers a choice of scope; for tests.</summary>
    internal bool OffersScopes => _scopeButton.Flyout is not null;

    /// <summary>The line under the results that says what else could be searched, if shown; for tests.</summary>
    internal string? Hint => _hint.IsVisible ? _hint.Text : null;

    /// <summary>The search running or last run, done once its results are all listed; for tests.</summary>
    internal Task Running { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Sets the workspace and, for a folder, its files as the explorer lists them. A search with a text runs again,
    /// keeping its results until the new ones are ready, so a saved file does not make the list jump. Another workspace,
    /// or none, puts the scope back to the workspace.
    /// </summary>
    public void SetWorkspace(Workspaces.Workspace? workspace, IReadOnlyList<FolderEntry>? entries)
    {
        var same = workspace is null ? _workspace is null : workspace.IsSamePlace(_workspace);
        if (!same)
        {
            _collapsed.Clear();
            _scope = SearchScope.Workspace;
        }
        _workspace = workspace;
        _folder = (workspace as Workspaces.FolderWorkspace)?.Folder;
        _entries = _folder is not null || workspace is Workspaces.DriveWorkspace ? entries : null;
        SetDriveNames(workspace is Workspaces.DriveWorkspace ? _entries : null);
        ShowScope();
        Run(replaceAtEnd: same);
    }

    /// <summary>Picks what to search, as the scope menu does; the choice stays until the workspace changes.</summary>
    public void SetScope(SearchScope scope)
    {
        if (_scope == scope)
        {
            return;
        }
        _scope = scope;
        _collapsed.Clear();
        ShowScope();
        Run(replaceAtEnd: false);
    }

    /// <summary>
    /// Called when the window's tabs, or the text of one, changed: a search of the open tabs runs again once the changes
    /// pause.
    /// </summary>
    public void OnTabsChanged()
    {
        if (Scope != SearchScope.OpenTabs)
        {
            return;
        }
        ShowScope();
        if (Query.Length > 0)
        {
            _tabsChanged.Stop();
            _tabsChanged.Start();
        }
    }

    /// <summary>Puts the caret in the field, with <paramref name="text"/> in it when given, and selects its text.</summary>
    public void FocusField(string? text = null)
    {
        if (!string.IsNullOrEmpty(text) && text != _field.Text)
        {
            _field.Text = text;
            Search();
        }
        Dispatcher.UIThread.Post(() =>
        {
            _field.Focus();
            _field.SelectAll();
        }, DispatcherPriority.Loaded);
    }

    /// <summary>Starts the search at once, as Enter does.</summary>
    public void Search()
    {
        _typing.Stop();
        Run(replaceAtEnd: false);
    }

    /// <summary>Chooses a match, as a click on it does; for tests.</summary>
    internal void Choose(FolderSearchFile file, FolderSearchMatch match) =>
        MatchChosen?.Invoke(this, new FolderSearchHit(file.FullPath, match, Query, MatchCase)
        {
            Tab = _groups.FirstOrDefault(g => g.File.FullPath == file.FullPath)?.Tab?.View,
        });

    public void Dispose()
    {
        _typing.Stop();
        _tabsChanged.Stop();
        _cancel?.Cancel();
        _cancel?.Dispose();
        _cancel = null;
    }

    private void OnTyped()
    {
        _typing.Stop();
        if (Query.Length == 0)
        {
            // Clearing the field ends the search at once.
            Search();
            return;
        }
        _typing.Start();
    }

    private void OnFieldKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Search();
            e.Handled = true;
        }
        else if (e.Key == Key.Down && _groups.Count > 0)
        {
            _tree.SelectedItem = _groups[0];
            _tree.Focus(NavigationMethod.Directional);
            e.Handled = true;
        }
    }

    /// <summary>
    /// Shows the scope line: the workspace's name, or the number of open tabs, with the menu to switch only when there
    /// is a workspace to search; and the hint of what else could be searched.
    /// </summary>
    private void ShowScope()
    {
        var scope = Scope;
        var searchable = IsSearchable;
        var tabsLabel = Loc.F(nameof(Strings.Search_OpenTabs), _tabs().Count);
        _scopeText.Text = scope == SearchScope.Workspace ? _workspace!.Name : tabsLabel;
        _scopeIcon.Icon = scope == SearchScope.Workspace ? WorkspaceIcon() : AppIcons.Columns2;
        _scopeChevron.IsVisible = searchable;
        if (searchable)
        {
            var workspaceItem = new MenuItem { Header = Loc.F(nameof(Strings.Search_ScopeWorkspace), _workspace!.Name), ToggleType = MenuItemToggleType.Radio, IsChecked = scope == SearchScope.Workspace };
            workspaceItem.Click += (_, _) => SetScope(SearchScope.Workspace);
            var tabsItem = new MenuItem { Header = tabsLabel, ToggleType = MenuItemToggleType.Radio, IsChecked = scope == SearchScope.OpenTabs };
            tabsItem.Click += (_, _) => SetScope(SearchScope.OpenTabs);
            _scopeMenu.ItemsSource = new[] { workspaceItem, tabsItem };
            _scopeButton.Flyout = _scopeMenu;
        }
        else
        {
            _scopeButton.Flyout = null;
        }
        _hint.Text = _workspace switch
        {
            null => Loc.T(nameof(Strings.Search_NoWorkspaceHint)),
            Workspaces.RepositoryWorkspace => Loc.T(nameof(Strings.Search_RepositoryHint)),
            _ => null,
        };
        _hint.IsVisible = _hint.Text is not null;
    }

    private Geometry WorkspaceIcon() => _workspace is Workspaces.DriveWorkspace ? AppIcons.Cloud : AppIcons.Folder;

    /// <summary>
    /// Runs the search for the field's text, cancelling the one running. The results show as files are read, or, with
    /// <paramref name="replaceAtEnd"/>, all at once when the search is done.
    /// </summary>
    private void Run(bool replaceAtEnd)
    {
        _cancel?.Cancel();
        _cancel?.Dispose();
        _cancel = null;
        var query = Query;
        var scope = Scope;
        if (query.Length == 0)
        {
            _groups.Clear();
            _reachedLimit = false;
            _searching = false;
            ShowStatus();
            Running = Task.CompletedTask;
            return;
        }
        _cancel = new CancellationTokenSource();
        var token = _cancel.Token;
        IAsyncEnumerable<FolderSearchFile> files;
        if (scope == SearchScope.Workspace && _workspace is Workspaces.DriveWorkspace)
        {
            _runTabs = null;
            files = FolderSearch.SearchAsync(FolderSearch.Files(_entries!).ToList(), DriveReader!(), query, MatchCase, token);
        }
        else if (scope == SearchScope.Workspace)
        {
            _runTabs = null;
            files = FolderSearch.SearchAsync(_entries!, query, MatchCase, _openTexts(), token);
        }
        else
        {
            var tabs = _tabs().ToDictionary(t => t.Key, StringComparer.Ordinal);
            _runTabs = tabs;
            files = FolderSearch.SearchAsync(tabs.Keys.ToList(), key => tabs[key].Text, query, MatchCase, token);
        }
        Running = RunAsync(files, replaceAtEnd, token);
    }

    private async Task RunAsync(IAsyncEnumerable<FolderSearchFile> files, bool replaceAtEnd, CancellationToken cancellationToken)
    {
        var found = new List<FolderSearchFile>();
        if (!replaceAtEnd)
        {
            _groups.Clear();
            _reachedLimit = false;
        }
        _searching = true;
        ShowStatus();
        try
        {
            await foreach (var file in files.WithCancellation(cancellationToken))
            {
                // A file read while a newer search started is not this search's to show.
                cancellationToken.ThrowIfCancellationRequested();
                if (replaceAtEnd)
                {
                    found.Add(file);
                }
                else
                {
                    Add(file);
                    ShowStatus();
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // A newer search took over and shows its own results.
            return;
        }
        if (replaceAtEnd)
        {
            _groups.Clear();
            _reachedLimit = false;
            foreach (var file in found)
            {
                Add(file);
            }
        }
        _searching = false;
        ShowStatus();
    }
}
