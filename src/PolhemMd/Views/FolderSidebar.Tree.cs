using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using PolhemMd.Folders;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>The list of the explorer: its rows, the folders left open, and the open document selected in it.</summary>
internal sealed partial class FolderSidebar
{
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
            var newTab = LocBindings.Bind(new MenuItem(), Avalonia.Controls.Primitives.HeaderedSelectingItemsControl.HeaderProperty, nameof(Strings.Sidebar_OpenInNewTab));
            newTab.Click += (_, _) => Activate(entry, inNewTab: true);
            item.ContextMenu = new ContextMenu { Items = { newTab } };
        }
        // Only a file on this computer can be included in the AI chat, which reads it from disk.
        if (!entry.IsDirectory && _folder is not null)
        {
            var included = IsIncluded(entry.FullPath);
            var toggle = LocBindings.Bind(new MenuItem(), Avalonia.Controls.Primitives.HeaderedSelectingItemsControl.HeaderProperty, included ? nameof(Strings.Sidebar_Exclude) : nameof(Strings.Sidebar_Include));
            toggle.Click += (_, _) => SetIncluded(entry.FullPath, !included);
            item.ContextMenu!.Items.Add(toggle);
            if (included)
            {
                var tag = new IconGlyph(AppIcons.Sparkles, 12) { Margin = new Thickness(6, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center };
                TextElement.SetForeground(tag, AppTheme.AccentForeground);
                LocBindings.Bind(tag, ToolTip.TipProperty, nameof(Strings.Sidebar_IncludedTip));
                LocBindings.Bind(tag, Avalonia.Automation.AutomationProperties.NameProperty, nameof(Strings.Sidebar_Included));
                DockPanel.SetDock(tag, Dock.Right);
                item.Children.Add(tag);
            }
        }
        item.Children.Add(name);
        return item;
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

    /// <summary>Selects the open document again, or nothing when it is not in the list.</summary>
    private void RestoreSelection()
    {
        _selectingFromCode = true;
        _tree.SelectedItem = null;
        _selectingFromCode = false;
        Highlight(_highlighted);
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
