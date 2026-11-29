using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Documents;
using PolhemMd.Folders;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>The Markdown files under a folder, read again whenever something in the folder changes.</summary>
internal sealed class FolderSidebar : UserControl, IDisposable
{
    private readonly TextBlock _title;
    private readonly TreeView _tree;
    private readonly Panel _empty;
    private readonly HashSet<string> _expanded = new(StringComparer.Ordinal);
    private readonly List<string> _included = [];
    private FileChangeWatcher? _watcher;
    private string? _folder;
    private string? _highlighted;
    private bool _selectingFromCode;
    private bool _rightButtonDown;

    public FolderSidebar()
    {
        _title = new TextBlock
        {
            FontWeight = FontWeight.SemiBold,
            Margin = new Thickness(12, 10, 12, 6),
            TextTrimming = TextTrimming.CharacterEllipsis,
        };

        _tree = new TreeView
        {
            ItemTemplate = new FuncTreeDataTemplate<FolderEntry>(CreateItem, entry => entry.Children),
        };
        _tree.SelectionChanged += OnSelectionChanged;
        // The tree selects the item a right click lands on, but that click is for the item's menu, not for opening it.
        _tree.AddHandler(PointerPressedEvent, (_, e) => _rightButtonDown = e.GetCurrentPoint(_tree).Properties.IsRightButtonPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
        _tree.AddHandler(PointerReleasedEvent, (_, _) => _rightButtonDown = false, RoutingStrategies.Tunnel, handledEventsToo: true);
        _tree.ContainerPrepared += (_, e) =>
        {
            if (e.Container is TreeViewItem { DataContext: FolderEntry { IsDirectory: true } entry } item)
            {
                item.IsExpanded = _expanded.Contains(entry.FullPath);
                item.PropertyChanged += OnItemPropertyChanged;
            }
        };
        _tree.ContainerClearing += (_, e) =>
        {
            if (e.Container is TreeViewItem item)
            {
                item.PropertyChanged -= OnItemPropertyChanged;
            }
        };

        var openButton = new Button { Content = "Open Folder…", HorizontalAlignment = HorizontalAlignment.Center };
        openButton.Click += (_, _) => OpenFolderRequested?.Invoke(this, EventArgs.Empty);
        _empty = new StackPanel
        {
            Spacing = 10,
            Margin = new Thickness(16, 24),
            Children =
            {
                AppTheme.Secondary(new TextBlock { Text = "No folder open", HorizontalAlignment = HorizontalAlignment.Center }),
                openButton,
            },
        };

        var root = new DockPanel();
        DockPanel.SetDock(_title, Dock.Top);
        root.Children.Add(_title);
        root.Children.Add(new Panel { Children = { _tree, _empty } });
        Content = root;
        ShowEmpty();
    }

    /// <summary>A Markdown file in the list was picked.</summary>
    public event EventHandler<string>? FileActivated;

    public event EventHandler? OpenFolderRequested;

    /// <summary>The files the user included in the AI chat changed.</summary>
    public event EventHandler? IncludedChanged;

    public string? Folder => _folder;

    /// <summary>The files the user included in the AI chat, in the order they were included.</summary>
    public IReadOnlyList<string> IncludedFiles => _included;

    /// <summary>Includes a file in the AI chat, or takes it out.</summary>
    public void SetIncluded(string path, bool include)
    {
        var index = _included.FindIndex(p => Workspace.PathsEqual(p, path));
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
        if (_included.Count > 0)
        {
            // The included files belong to the folder that was shown.
            _included.Clear();
            IncludedChanged?.Invoke(this, EventArgs.Empty);
        }
        _folder = Path.GetFullPath(folder);
        _expanded.Clear();
        _title.Text = Path.GetFileName(Path.TrimEndingDirectorySeparator(_folder));
        ToolTip.SetTip(_title, _folder);
        Refresh();
        _watcher = FileChangeWatcher.ForFolder(_folder, () => Workspace.Post(Refresh));
    }

    /// <summary>Selects the file in the list, when it is there, without opening it again.</summary>
    public void Highlight(string? path)
    {
        _highlighted = path;
        if (path is null || _tree.ItemsSource is not IReadOnlyList<FolderEntry> entries)
        {
            return;
        }
        var chain = FindChain(entries, path);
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

    private void Refresh()
    {
        if (_folder is null)
        {
            return;
        }
        if (!Directory.Exists(_folder))
        {
            _tree.ItemsSource = null;
            ShowEmpty();
            return;
        }
        _tree.ItemsSource = FolderScanner.Scan(_folder);
        _tree.IsVisible = true;
        _empty.IsVisible = false;
        _title.IsVisible = true;
        Highlight(_highlighted);
    }

    private Control CreateItem(FolderEntry entry, INameScope _)
    {
        var name = new TextBlock
        {
            Text = entry.Name,
            FontWeight = entry.IsDirectory ? FontWeight.SemiBold : FontWeight.Normal,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (entry.IsDirectory)
        {
            return name;
        }
        var included = IsIncluded(entry.FullPath);
        var toggle = new MenuItem { Header = included ? "Remove from AI Chat" : "Include in AI Chat" };
        toggle.Click += (_, _) => SetIncluded(entry.FullPath, !included);
        var item = new DockPanel { ContextMenu = new ContextMenu { Items = { toggle } }, Background = Brushes.Transparent };
        if (included)
        {
            var tag = new Border
            {
                Background = ProposalStyle.TargetBackground,
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(4, 0),
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = "AI", FontSize = 10, FontWeight = FontWeight.SemiBold },
            };
            ToolTip.SetTip(tag, "Sent with each message in the AI chat");
            DockPanel.SetDock(tag, Dock.Right);
            item.Children.Add(tag);
        }
        item.Children.Add(name);
        return item;
    }

    private bool IsIncluded(string path) => _included.Exists(p => Workspace.PathsEqual(p, path));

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
        _title.IsVisible = _folder is not null;
    }

    private void OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_rightButtonDown && !_selectingFromCode)
        {
            Workspace.Post(RestoreSelection);
            return;
        }
        if (!_selectingFromCode && _tree.SelectedItem is FolderEntry { IsDirectory: false } entry)
        {
            FileActivated?.Invoke(this, entry.FullPath);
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

    private static List<FolderEntry>? FindChain(IReadOnlyList<FolderEntry> entries, string path)
    {
        foreach (var entry in entries)
        {
            if (Workspace.PathsEqual(entry.FullPath, path))
            {
                return [entry];
            }
            if (entry.IsDirectory && FindChain(entry.Children, path) is { } chain)
            {
                chain.Insert(0, entry);
                return chain;
            }
        }
        return null;
    }
}
