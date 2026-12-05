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
/// The sidebar panel that finds a text in the Markdown files of the open folder (polhem-dev/polhem-md#121). Each search
/// reads the files again; the results are grouped by file, and choosing a match opens it.
/// </summary>
internal sealed partial class FolderSearchPanel : UserControl, IDisposable
{
    /// <summary>How long typing pauses before the search starts.</summary>
    private static readonly TimeSpan s_typingPause = TimeSpan.FromMilliseconds(300);

    private readonly Func<IReadOnlyDictionary<string, string>> _openTexts;
    private readonly TextBox _field;
    private readonly IconToggleButton _matchCase;
    private readonly TextBlock _status;
    private readonly TreeView _tree;
    private readonly Control _results;
    private readonly Control _noFolder;
    private readonly DispatcherTimer _typing;
    private readonly ObservableCollection<ResultGroup> _groups = [];
    private readonly HashSet<string> _collapsed = new(StringComparer.Ordinal);
    private CancellationTokenSource? _cancel;
    private string? _folder;
    private IReadOnlyList<FolderEntry>? _entries;
    private bool _reachedLimit;
    private bool _searching;

    // Whether the press that a tap ends already opened its match by selecting it, so the tap does not open it twice.
    private bool _openedOnPress;

    /// <param name="openTexts">
    /// The texts of the open files with changes not yet saved, by full path, which a search reads instead of the files.
    /// </param>
    public FolderSearchPanel(Func<IReadOnlyDictionary<string, string>> openTexts)
    {
        _openTexts = openTexts;
        var title = Loc.Bind(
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
        _field = Loc.Bind(new TextBox { FontSize = 12, InnerRightContent = _matchCase }, TextBox.PlaceholderTextProperty, nameof(Strings.Search_Field));
        Loc.Bind(_field, Avalonia.Automation.AutomationProperties.NameProperty, nameof(Strings.Search_Field));
        _field.TextChanged += (_, _) => OnTyped();
        _field.KeyDown += OnFieldKeyDown;
        _typing = new DispatcherTimer { Interval = s_typingPause };
        _typing.Tick += (_, _) => Search();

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

        var fieldArea = new StackPanel { Margin = new Thickness(AppTheme.Space2, 0), Children = { _field, _status } };
        var results = new DockPanel();
        DockPanel.SetDock(fieldArea, Dock.Top);
        results.Children.Add(fieldArea);
        results.Children.Add(_tree);
        _results = results;

        var openButton = Loc.Bind(new Button { HorizontalAlignment = HorizontalAlignment.Center }, ContentProperty, nameof(Strings.MenuItem_OpenFolder));
        openButton.Classes.Add("accent");
        openButton.Click += (_, _) => OpenFolderRequested?.Invoke(this, EventArgs.Empty);
        _noFolder = new StackPanel
        {
            Spacing = AppTheme.Space2,
            Margin = new Thickness(AppTheme.Space4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                AppTheme.Bind(new IconGlyph(AppIcons.Search, 32) { HorizontalAlignment = HorizontalAlignment.Center }, TextElement.ForegroundProperty, AppTheme.SecondaryText),
                Loc.Bind(new TextBlock { FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center }, TextBlock.TextProperty, nameof(Strings.Sidebar_NoWorkspace)),
                Loc.Bind(
                    AppTheme.Secondary(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center }),
                    TextBlock.TextProperty,
                    nameof(Strings.Search_NoFolderText)),
                new Border { Height = AppTheme.Space1 },
                openButton,
            },
        };

        var root = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);
        root.Children.Add(new Panel { Children = { _results, _noFolder } });
        Content = root;
        Loc.Follow(this, ShowStatus);
        ShowFolderState();
    }

    /// <summary>A match was chosen, to be opened as a click in the sidebar opens a file.</summary>
    public event EventHandler<FolderSearchHit>? MatchChosen;

    /// <summary>Open Folder was clicked in the panel shown without a folder.</summary>
    public event EventHandler? OpenFolderRequested;

    /// <summary>The text in the field.</summary>
    public string Query => _field.Text ?? string.Empty;

    /// <summary>Whether the search matches case.</summary>
    public bool MatchCase
    {
        get => _matchCase.IsChecked == true;
        set => _matchCase.IsChecked = value;
    }

    /// <summary>The files with matches the panel lists, in its order; for tests.</summary>
    internal IReadOnlyList<FolderSearchFile> Results => [.. _groups.Select(g => g.File)];

    /// <summary>What the panel says under the field, or <see langword="null"/> when it says nothing; for tests.</summary>
    internal string? Status => _status.IsVisible ? _status.Text : null;

    /// <summary>Whether the panel shows that no folder is open; for tests.</summary>
    internal bool ShowsNoFolder => _noFolder.IsVisible;

    /// <summary>The search running or last run, done once its results are all listed; for tests.</summary>
    internal Task Running { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Sets the folder searched and its files, as the folder sidebar lists them, or none. A search with a text runs
    /// again, keeping its results until the new ones are ready, so a saved file does not make the list jump.
    /// </summary>
    public void SetFolder(string? folder, IReadOnlyList<FolderEntry>? entries)
    {
        var sameFolder = folder is not null && _folder is not null && AppSession.PathsEqual(folder, _folder);
        if (!sameFolder)
        {
            _collapsed.Clear();
        }
        _folder = folder;
        _entries = entries;
        ShowFolderState();
        Run(replaceAtEnd: sameFolder);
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
        MatchChosen?.Invoke(this, new FolderSearchHit(file.FullPath, match, Query, MatchCase));

    public void Dispose()
    {
        _typing.Stop();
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

    private void ShowFolderState()
    {
        _results.IsVisible = _folder is not null;
        _noFolder.IsVisible = _folder is null;
    }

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
        if (query.Length == 0 || _entries is null)
        {
            _groups.Clear();
            _reachedLimit = false;
            _searching = false;
            ShowStatus();
            Running = Task.CompletedTask;
            return;
        }
        _cancel = new CancellationTokenSource();
        Running = RunAsync(_entries, query, MatchCase, replaceAtEnd, _cancel.Token);
    }

    private async Task RunAsync(IReadOnlyList<FolderEntry> entries, string query, bool matchCase, bool replaceAtEnd, CancellationToken cancellationToken)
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
            await foreach (var file in FolderSearch.SearchAsync(entries, query, matchCase, _openTexts(), cancellationToken))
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
