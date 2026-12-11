using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Folders;
using PolhemMd.Localization;
using PolhemMd.Theme;
using PolhemMd.Workspaces;

namespace PolhemMd.Views;

/// <summary>
/// One folder of a workspace in the single-view UI, as the Files app shows one: its subfolders, each opening a page of
/// its own, then its Markdown files. Search in the top bar finds the files under it by name.
/// </summary>
internal sealed class WorkspacePage : ContentPage
{
    private readonly MainView _main;
    private readonly WorkspaceListing _listing;
    private readonly IReadOnlyList<FolderEntry> _entries;
    private readonly StackPanel _list = new();
    private readonly Control _empty;
    private readonly TextBlock _emptyTitle;

    /// <summary>Shows a folder of the workspace.</summary>
    /// <param name="main">The view the page shows in.</param>
    /// <param name="listing">The workspace, as read when it was opened.</param>
    /// <param name="name">The folder's name, the page's title.</param>
    /// <param name="entries">The folder's files and subfolders.</param>
    public WorkspacePage(MainView main, WorkspaceListing listing, string name, IReadOnlyList<FolderEntry> entries)
    {
        _main = main;
        _listing = listing;
        _entries = entries;
        Header = MainView.PageTitle(name);
        SearchBox = LocBindings.Bind(new TextBox { Margin = new Thickness(AppTheme.Space4, AppTheme.Space2), IsVisible = false }, TextBox.PlaceholderTextProperty, nameof(Strings.Workspace_FindFile));
        SearchBox.TextChanged += (_, _) => Fill();
        SearchButton = new IconToggleButton(AppIcons.Search, nameof(Strings.Activity_Search));
        SearchButton.IsCheckedChanged += (_, _) =>
        {
            SearchBox.IsVisible = SearchButton.IsChecked == true;
            if (SearchBox.IsVisible)
            {
                SearchBox.Focus();
            }
            else
            {
                SearchBox.Text = string.Empty;
            }
        };
        NavigationPage.SetTopCommandBar(this, SearchButton);

        _emptyTitle = new TextBlock { FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
        var emptyPanel = new StackPanel { Spacing = AppTheme.Space2, Margin = new Thickness(AppTheme.Space4, AppTheme.Space4 * 2), Children = { _emptyTitle } };
        if (listing.Workspace is DriveWorkspace && entries.Count == 0)
        {
            // Drive lets the app see only the files it made or the user picked, which is why a full folder can show empty.
            emptyPanel.Children.Add(LocBindings.Bind(
                AppTheme.Secondary(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center }),
                TextBlock.TextProperty,
                nameof(Strings.Sidebar_DriveEmptyText)));
        }
        _empty = emptyPanel;
        var root = new DockPanel();
        DockPanel.SetDock(SearchBox, Dock.Top);
        root.Children.Add(SearchBox);
        root.Children.Add(new ScrollViewer { Content = new StackPanel { Margin = new Thickness(0, AppTheme.Space1), Children = { _list, _empty } } });
        Content = root;
        Fill();
    }

    /// <summary>Shows and hides the search field.</summary>
    internal IconToggleButton SearchButton { get; }

    /// <summary>Where the name to find is typed.</summary>
    internal TextBox SearchBox { get; }

    /// <summary>The rows listed now: the folder's content, or the files found.</summary>
    internal IEnumerable<Button> Rows => _list.Children.OfType<Button>();

    /// <summary>What the page says when it lists nothing, or <see langword="null"/> while it lists something.</summary>
    internal string? EmptyText => _empty.IsVisible ? _emptyTitle.Text : null;

    protected override Type StyleKeyOverride => typeof(ContentPage);

    /// <summary>Lists the folder's content, or the files under it whose name holds the text searched for.</summary>
    private void Fill()
    {
        _list.Children.Clear();
        var text = SearchBox.Text?.Trim() ?? string.Empty;
        if (text.Length == 0)
        {
            foreach (var entry in _entries)
            {
                _list.Children.Add(Row(entry, null));
            }
            _emptyTitle.Text = Loc.T(nameof(Strings.Workspace_Empty));
        }
        else
        {
            foreach (var (entry, folder) in Files(_entries, string.Empty).Where(f => f.Entry.Name.Contains(text, StringComparison.OrdinalIgnoreCase)))
            {
                _list.Children.Add(Row(entry, folder));
            }
            _emptyTitle.Text = Loc.T(nameof(Strings.Search_NoResults));
        }
        _empty.IsVisible = _list.Children.Count == 0;
    }

    private Button Row(FolderEntry entry, string? folder)
    {
        var row = PageRow.Create(entry.IsDirectory ? AppIcons.Folder : AppIcons.FileText, new TextBlock { Text = entry.Name }, folder, entry.IsDirectory);
        row.Click += (_, _) => _ = entry.IsDirectory
            ? _main.Pages.PushAsync(new WorkspacePage(_main, _listing, entry.Name, entry.Children))
            : _main.OpenWorkspaceFileAsync(_listing, entry);
        return row;
    }

    /// <summary>The files under the entries at any depth, each with the folders between this page and it.</summary>
    private static IEnumerable<(FolderEntry Entry, string Folder)> Files(IReadOnlyList<FolderEntry> entries, string folder)
    {
        foreach (var entry in entries)
        {
            if (entry.IsDirectory)
            {
                foreach (var file in Files(entry.Children, folder.Length == 0 ? entry.Name : $"{folder}/{entry.Name}"))
                {
                    yield return file;
                }
            }
            else
            {
                yield return (entry, folder);
            }
        }
    }
}
