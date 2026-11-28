using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Documents;
using PolhemMd.Folders;

namespace PolhemMd.Views;

/// <summary>The Markdown files under a folder, read again whenever something in the folder changes.</summary>
internal sealed class FolderSidebar : UserControl, IDisposable
{
    private readonly TextBlock _title;
    private readonly TreeView _tree;
    private readonly Panel _empty;
    private readonly HashSet<string> _expanded = new(StringComparer.Ordinal);
    private FileChangeWatcher? _watcher;
    private string? _folder;
    private string? _highlighted;
    private bool _selectingFromCode;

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
            ItemTemplate = new FuncTreeDataTemplate<FolderEntry>(
                (entry, _) => new TextBlock
                {
                    Text = entry.Name,
                    FontWeight = entry.IsDirectory ? FontWeight.SemiBold : FontWeight.Normal,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                },
                entry => entry.Children),
        };
        _tree.SelectionChanged += OnSelectionChanged;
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
                new TextBlock { Text = "No folder open", Opacity = 0.6, HorizontalAlignment = HorizontalAlignment.Center },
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

    public string? Folder => _folder;

    public void ShowFolder(string folder)
    {
        _watcher?.Dispose();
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

    private void ShowEmpty()
    {
        _tree.IsVisible = false;
        _empty.IsVisible = true;
        _title.IsVisible = _folder is not null;
    }

    private void OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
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
