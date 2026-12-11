using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The tabs of a window's documents, above them: each with the document's name, a dot while it has unsaved changes, and
/// a button that closes it. Documents of the same name also show their folder, and the preview tab's name is in italics.
/// </summary>
internal sealed class DocumentTabBar : UserControl
{
    /// <summary>The theme's background of the window, which the document shown sits on, so its tab joins it.</summary>
    private const string DocumentBackground = "SystemControlBackgroundAltHighBrush";

    private readonly StackPanel _items = new() { Orientation = Orientation.Horizontal };
    private readonly ScrollViewer _scroll;
    private string _shown = string.Empty;

    public DocumentTabBar()
    {
        _scroll = new ScrollViewer
        {
            Content = _items,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
        };
        var border = new Border { Height = 34, BorderThickness = new Thickness(0, 0, 0, 1), Child = _scroll };
        AppTheme.Bind(border, Border.BorderBrushProperty, AppTheme.Divider);
        AppTheme.Bind(border, Border.BackgroundProperty, AppTheme.PanelBackground);
        Content = border;
        // A wheel that turns up and down scrolls the tabs across.
        _scroll.AddHandler(PointerWheelChangedEvent, (_, e) =>
        {
            _scroll.Offset = new Vector(_scroll.Offset.X - (e.Delta.Y + e.Delta.X) * 40, 0);
            e.Handled = true;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }

    /// <summary>A tab was clicked.</summary>
    public event EventHandler<DocumentView>? TabPicked;

    /// <summary>The preview tab's name was double-clicked, to keep the tab.</summary>
    public event EventHandler<DocumentView>? TabKept;

    /// <summary>A tab's close button, or a middle click on it, asked to close it.</summary>
    public event EventHandler<DocumentView>? TabCloseRequested;

    /// <summary>The tabs' names as shown, in order; for tests.</summary>
    internal IReadOnlyList<string> Names { get; private set; } = [];

    /// <summary>The branch each tab is marked with, or <see langword="null"/> for a tab not marked, in order; for tests.</summary>
    internal IReadOnlyList<string?> BranchMarks { get; private set; } = [];

    /// <summary>
    /// Shows the tabs, <paramref name="active"/> marked; a tab of the <paramref name="workspace"/>'s repository on another
    /// branch shows that branch. Nothing is drawn again when nothing changed.
    /// </summary>
    public void Show(IReadOnlyList<DocumentView> tabs, DocumentView active, Workspaces.Workspace? workspace)
    {
        var names = Labels(tabs);
        var marks = tabs.Select(t => OtherBranch(t.Document, workspace)).ToList();
        var shown = string.Join("\n", tabs.Select((t, i) => $"{t.GetHashCode()}|{names[i]}|{marks[i]}|{t.Document.Title}|{t.ShowsUnsavedChanges}|{t.IsPreview}|{t == active}|{Loc.Culture.Name}"));
        if (shown == _shown)
        {
            return;
        }
        _shown = shown;
        Names = names;
        BranchMarks = marks;
        _items.Children.Clear();
        for (var i = 0; i < tabs.Count; i++)
        {
            var tab = Tab(tabs[i], names[i], marks[i], tabs[i] == active);
            _items.Children.Add(tab);
            if (tabs[i] == active)
            {
                tab.AttachedToVisualTree += (_, _) => tab.BringIntoView();
            }
        }
    }

    /// <summary>
    /// The tabs' names: the document's file name, and for documents of the same name the folder too. A front matter title
    /// is often too long for a tab, so it shows in the tab's tooltip instead.
    /// </summary>
    internal static List<string> Labels(IReadOnlyList<DocumentView> tabs)
    {
        var plain = tabs.Select(t => t.Document.DisplayName).ToList();
        var names = new List<string>(plain.Count);
        for (var i = 0; i < tabs.Count; i++)
        {
            var name = plain[i];
            var same = plain.Count(n => string.Equals(n, name, StringComparison.Ordinal)) > 1;
            names.Add(same && Folder(tabs[i]) is { } folder ? $"{name} — {folder}" : name);
        }
        return names;
    }

    private static string? Folder(DocumentView tab)
    {
        var document = tab.Document;
        if (document.Path is { } path)
        {
            return Path.GetFileName(Path.GetDirectoryName(path));
        }
        return document.GitHub?.File is { } file ? file.Name : null;
    }

    /// <summary>
    /// The branch of a GitHub file of the workspace's repository that is not on the branch the workspace lists, or
    /// <see langword="null"/> for any other document.
    /// </summary>
    internal static string? OtherBranch(Documents.MarkdownDocument document, Workspaces.Workspace? workspace) =>
        workspace is Workspaces.RepositoryWorkspace repository && document.GitHub?.File is { } file
            && repository.IsRepository(file) && !repository.ContainsFile(file)
            ? file.Branch
            : null;

    /// <summary>The tab's tooltip: the document's front matter title, when it has one, above where the document is.</summary>
    internal static string? Tip(Documents.MarkdownDocument document)
    {
        var place = document.Path ?? document.GitHub?.File.WebAddress.ToString()
            ?? (document.Drive is { } drive ? $"Google Drive: {drive.File.Name}" : null) ?? document.Address?.ToString();
        if (document.Title is not { } title)
        {
            return place;
        }
        return place is null ? title : title + "\n" + place;
    }

    private Border Tab(DocumentView view, string name, string? branch, bool active)
    {
        var text = new TextBlock
        {
            Text = name,
            FontSize = 12,
            MaxWidth = 220,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            FontStyle = view.IsPreview ? FontStyle.Italic : FontStyle.Normal,
        };
        if (!active)
        {
            AppTheme.Secondary(text);
        }
        var dot = AppTheme.Bind(
            new Avalonia.Controls.Shapes.Ellipse { Width = 7, Height = 7, VerticalAlignment = VerticalAlignment.Center, IsVisible = view.ShowsUnsavedChanges },
            Avalonia.Controls.Shapes.Shape.FillProperty,
            AppTheme.SecondaryText);
        LocBindings.Bind(dot, ToolTip.TipProperty, nameof(Strings.Document_Edited));
        var close = new IconButton(AppIcons.X, nameof(Strings.Tab_Close), Shortcuts.Command(Key.W)) { Width = 20, Height = 20 };
        close.Content = new IconGlyph(AppIcons.X, 12);
        close.Click += (_, e) =>
        {
            e.Handled = true;
            TabCloseRequested?.Invoke(this, view);
        };
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children = { text, dot, close },
        };
        if (branch is not null)
        {
            var mark = AppTheme.Bind(new IconGlyph(AppIcons.GitBranch, 12) { VerticalAlignment = VerticalAlignment.Center }, TextElement.ForegroundProperty, AppTheme.SecondaryText);
            row.Children.Insert(0, mark);
        }
        var tab = new Border
        {
            Padding = new Thickness(AppTheme.Space3, 0, AppTheme.Space1, 0),
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = row,
            Background = Brushes.Transparent,
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        AppTheme.Bind(tab, Border.BorderBrushProperty, AppTheme.Divider);
        if (active)
        {
            AppTheme.Bind(tab, Border.BackgroundProperty, DocumentBackground);
        }
        var tip = Tip(view.Document);
        if (branch is not null)
        {
            var onBranch = Loc.F(nameof(Strings.Tab_OnBranch), branch);
            tip = tip is null ? onBranch : onBranch + "\n" + tip;
        }
        ToolTip.SetTip(tab, tip);
        tab.PointerPressed += (_, e) =>
        {
            var point = e.GetCurrentPoint(tab).Properties;
            if (point.IsMiddleButtonPressed)
            {
                TabCloseRequested?.Invoke(this, view);
                e.Handled = true;
            }
            else if (point.IsLeftButtonPressed)
            {
                TabPicked?.Invoke(this, view);
                // NOTE: the first click may have drawn the tabs again, so the second is counted here rather than
                // waiting for a double tap on a tab that is no longer shown.
                if (e.ClickCount == 2 && view.IsPreview)
                {
                    TabKept?.Invoke(this, view);
                }
            }
        };
        return tab;
    }
}
