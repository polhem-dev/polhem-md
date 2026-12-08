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

/// <summary>The results of the folder search panel: a row for each file with matches, and one for each match under it.</summary>
internal sealed partial class FolderSearchPanel
{
    private void Add(FolderSearchFile file)
    {
        if (_runTabs?.GetValueOrDefault(file.FullPath) is { } tab)
        {
            var tabGroup = new ResultGroup(file, tab.Detail ?? string.Empty) { Tab = tab };
            tabGroup.Lines = [.. file.Matches.Select(m => new ResultLine(tabGroup, m))];
            tabGroup.ShowFolder();
            _groups.Add(tabGroup);
            _reachedLimit |= file.ReachedLimit;
            return;
        }
        var name = FileName(file.FullPath);
        var group = new ResultGroup(file, RelativeFolder(file.FullPath));
        group.Lines = [.. file.Matches.Select(m => new ResultLine(group, m))];
        foreach (var other in _groups.Where(g => g.Tab is null && string.Equals(FileName(g.File.FullPath), name, StringComparison.OrdinalIgnoreCase)))
        {
            other.ShowFolder();
            group.ShowFolder();
        }
        _groups.Add(group);
        _reachedLimit |= file.ReachedLimit;
    }

    /// <summary>The folder of a file relative to the open folder, or an empty text for a file at its top.</summary>
    private string RelativeFolder(string path)
    {
        if (_driveNames is not null)
        {
            return _driveNames.GetValueOrDefault(path).Folder ?? string.Empty;
        }
        if (_folder is null)
        {
            return string.Empty;
        }
        var relative = Path.GetRelativePath(_folder, Path.GetDirectoryName(path) ?? _folder);
        return relative == "." ? string.Empty : relative;
    }

    private void ShowStatus()
    {
        string? text = null;
        if (Query.Length > 0)
        {
            var matches = _groups.Sum(g => g.File.Matches.Count);
            if (_reachedLimit)
            {
                text = Loc.F(nameof(Strings.Search_Cut), FolderSearch.MaxMatches);
            }
            else if (matches == 0)
            {
                text = _searching ? null : Loc.T(nameof(Strings.Search_NoResults));
            }
            else
            {
                text = (matches, _groups.Count) switch
                {
                    (1, _) => Loc.T(nameof(Strings.Search_SummaryOne)),
                    (_, 1) => Loc.F(nameof(Strings.Search_SummaryOneFile), matches),
                    _ => Loc.F(nameof(Strings.Search_Summary), matches, _groups.Count),
                };
                if (_groups.Any(g => g.Tab is not null))
                {
                    text = Loc.F(nameof(Strings.Search_WithUnsaved), text);
                }
            }
        }
        _status.Text = text;
        _status.IsVisible = text is not null;
    }

    private void OnContainerPrepared(object? sender, ContainerPreparedEventArgs e)
    {
        if (e.Container is not TreeViewItem item)
        {
            return;
        }
        item.CornerRadius = AppTheme.SmallRadius;
        if (item.DataContext is ResultGroup group)
        {
            item.IsExpanded = !_collapsed.Contains(group.File.FullPath);
            item.PropertyChanged += OnItemPropertyChanged;
        }
    }

    /// <summary>Remembers a file's results being collapsed, so they stay so when the search runs again.</summary>
    private void OnItemPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == TreeViewItem.IsExpandedProperty && sender is TreeViewItem { DataContext: ResultGroup group } item)
        {
            if (item.IsExpanded)
            {
                _collapsed.Remove(group.File.FullPath);
            }
            else
            {
                _collapsed.Add(group.File.FullPath);
            }
        }
    }

    private void OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_tree.SelectedItem is ResultLine line && _tree.IsPointerOver)
        {
            _openedOnPress = true;
            Open(line);
        }
    }

    private void Open(ResultLine line) => Choose(line.Group.File, line.Match);

    private Control CreateItem(object item, INameScope _) => item switch
    {
        ResultGroup group => CreateGroupItem(group),
        ResultLine line => CreateLineItem(line),
        _ => new TextBlock(),
    };

    private DockPanel CreateGroupItem(ResultGroup group)
    {
        var icon = AppTheme.Bind(
            new IconGlyph(group.Tab?.Icon ?? AppIcons.FileText, 15) { Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center },
            TextElement.ForegroundProperty,
            AppTheme.SecondaryText);
        var count = AppTheme.Secondary(new TextBlock
        {
            Text = group.File.Matches.Count.ToString(Loc.Culture),
            FontSize = 11,
            Margin = new Thickness(AppTheme.Space2, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        });
        var tip = group.Tab is { } tab ? tab.Tip : FileTip(group.File.FullPath);
        var name = new TextBlock { Text = group.Tab?.Name ?? FileName(group.File.FullPath), TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeight.SemiBold };
        ToolTip.SetTip(name, tip);
        var detail = group.Tab is { Draft: true } ? string.Join(" · ", new[] { group.Folder, Loc.T(nameof(Strings.Search_Draft)) }.Where(t => t.Length > 0)) : group.Folder;
        var folder = AppTheme.Secondary(new TextBlock
        {
            Text = detail,
            FontSize = 11,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(AppTheme.Space2, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        });
        ToolTip.SetTip(folder, tip);
        group.AttachFolderLabel(folder);
        var names = new DockPanel();
        DockPanel.SetDock(name, Dock.Left);
        names.Children.Add(name);
        names.Children.Add(folder);
        var row = new DockPanel { Background = Brushes.Transparent };
        DockPanel.SetDock(icon, Dock.Left);
        row.Children.Add(icon);
        DockPanel.SetDock(count, Dock.Right);
        row.Children.Add(count);
        row.Children.Add(names);
        return row;
    }

    private static DockPanel CreateLineItem(ResultLine line)
    {
        var number = AppTheme.Secondary(new TextBlock
        {
            Text = line.Match.Line.ToString(Loc.Culture),
            FontSize = 11,
            MinWidth = 24,
            TextAlignment = TextAlignment.Right,
            Margin = new Thickness(0, 0, AppTheme.Space2, 0),
            VerticalAlignment = VerticalAlignment.Center,
        });
        var (excerpt, start) = line.Match.Excerpt();
        var text = new TextBlock { FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        text.Inlines!.Add(new Run(excerpt[..start]));
        text.Inlines.Add(new Run(excerpt.Substring(start, line.Match.Length)) { FontWeight = FontWeight.SemiBold, Background = AppTheme.AccentTint });
        text.Inlines.Add(new Run(excerpt[(start + line.Match.Length)..]));
        ToolTip.SetTip(text, line.Match.LineText.Trim());
        var row = new DockPanel { Background = Brushes.Transparent };
        DockPanel.SetDock(number, Dock.Left);
        row.Children.Add(number);
        row.Children.Add(text);
        return row;
    }

    /// <summary>A file's row in the results.</summary>
    private sealed class ResultGroup(FolderSearchFile file, string folder)
    {
        private bool _showsFolder;
        private TextBlock? _folderLabel;

        public FolderSearchFile File { get; } = file;

        /// <summary>The tab the matches are in, when the open tabs were searched.</summary>
        public SearchedTab? Tab { get; init; }

        /// <summary>The file's folder relative to the open folder, empty at its top.</summary>
        public string Folder { get; } = folder;

        public IReadOnlyList<ResultLine> Lines { get; set; } = [];

        /// <summary>Takes the label of <see cref="Folder"/> once the row is made; it shows when <see cref="ShowFolder"/> was called.</summary>
        public void AttachFolderLabel(TextBlock label)
        {
            _folderLabel = label;
            label.IsVisible = _showsFolder;
        }

        /// <summary>Shows the file's folder after its name, as when another file of the same name has matches.</summary>
        public void ShowFolder()
        {
            _showsFolder = true;
            if (_folderLabel is not null)
            {
                _folderLabel.IsVisible = true;
            }
        }
    }

    /// <summary>A match's row in the results.</summary>
    private sealed record ResultLine(ResultGroup Group, FolderSearchMatch Match);
}
