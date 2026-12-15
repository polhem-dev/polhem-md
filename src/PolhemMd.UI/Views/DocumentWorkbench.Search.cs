using Avalonia.Input;
using PolhemMd.Settings;
using PolhemMd.Theme;
using PolhemMd.Workspaces;

namespace PolhemMd.Views;

/// <summary>
/// The panel that searches the folder open as the workspace or the open tabs, and opening the matches it finds
/// (polhem-dev/polhem-md#121, polhem-dev/polhem-md#137).
/// </summary>
internal sealed partial class DocumentWorkbench
{
    private readonly FolderSearchPanel _searchPanel;

    /// <summary>The keys of Edit > Find in Folder, which also show the search panel.</summary>
    internal static KeyGesture FindInFolderGesture { get; } = Shortcuts.Command(Key.F, shift: true);

    /// <summary>The panel that searches the open folder; for tests.</summary>
    internal FolderSearchPanel SearchPanel => _searchPanel;

    /// <summary>
    /// Shows the search panel with the caret in its field, as Edit > Find in Folder does. A selection on one line in the
    /// document is put in the field.
    /// </summary>
    public void FindInFolder()
    {
        ShowPanel(PanelSearch);
        var selected = _mode == DocumentMode.Edit ? _active.Editor.SelectedText : _active.Viewer.SelectedText;
        _searchPanel.FocusField(string.IsNullOrEmpty(selected) || selected.Contains('\n', StringComparison.Ordinal) || selected.Contains('\r', StringComparison.Ordinal) ? null : selected);
    }

    private FolderSearchPanel CreateSearchPanel()
    {
        var panel = new FolderSearchPanel(_appSession.UnsavedTexts, SearchedTabs);
        panel.MatchChosen += (sender, hit) => _ = OpenSearchMatchAsync(hit);
        panel.DriveReader = DriveSearchReader;
        _sidebar.FolderChanged += (_, _) => panel.SetWorkspace(Workspace, _sidebar.Entries);
        return panel;
    }

    /// <summary>
    /// Reads the texts of the Drive folder in the sidebar for one search: a file with changes not yet uploaded is searched
    /// as its tab has it, and any other as Drive has it at the revision the listing gave.
    /// </summary>
    private Func<string, CancellationToken, Task<string?>> DriveSearchReader()
    {
        var unsaved = _appSession.UnsavedDriveTexts();
        var files = _sidebar.Drive?.Files;
        var client = _appSession.DriveClient;
        var cache = _appSession.DriveTexts;
        return (id, token) =>
        {
            if (unsaved.TryGetValue(id, out var text))
            {
                return Task.FromResult<string?>(text);
            }
            return files is not null && files.TryGetValue(id, out var file)
                ? cache.TextAsync(client, file, token)
                : Task.FromResult<string?>(null);
        };
    }

    /// <summary>The icon and the detail that name where a GitHub file is from in the search panel.</summary>
    private static (Avalonia.Media.Geometry Icon, string Detail) GitHubOrigin(Documents.MarkdownDocument document, GitHub.GitHubFile file, Workspaces.Workspace? workspace)
    {
        var otherBranch = DocumentTabBar.OtherBranch(document, workspace) is not null;
        var inWorkspace = workspace is RepositoryWorkspace repository && repository.IsRepository(file);
        return (otherBranch ? AppIcons.GitBranch : AppIcons.GitHub, inWorkspace ? file.Branch : $"{file.FullName} · {file.Branch}");
    }

    /// <summary>The workbench's tabs as the search panel searches them, each with where its document is from.</summary>
    private List<SearchedTab> SearchedTabs()
    {
        var workspace = Workspace;
        var names = DocumentTabBar.Labels(_tabs);
        return [.. _tabs.Select((view, i) =>
        {
            var document = view.Document;
            Avalonia.Media.Geometry icon;
            string? detail;
            if (document.GitHub?.File is { } file)
            {
                (icon, detail) = GitHubOrigin(document, file, workspace);
            }
            else if (document.Drive is not null)
            {
                icon = AppIcons.Cloud;
                detail = "Google Drive";
            }
            else if (document.Address is { } address)
            {
                icon = AppIcons.Globe;
                detail = address.Host;
            }
            else
            {
                icon = AppIcons.FileText;
                detail = document.Path is { } path ? Path.GetFileName(Path.GetDirectoryName(path)) : null;
            }
            return new SearchedTab(
                view,
                "tab:" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(view).ToString(System.Globalization.CultureInfo.InvariantCulture),
                names[i],
                icon,
                detail,
                (document.GitHub is not null || document.Drive is not null) && document.IsDirty,
                DocumentTabBar.Tip(document),
                document.Text);
        })];
    }

    /// <summary>
    /// Goes to a match: in its tab when the open tabs were searched, and else in its file, opened the way a click in the
    /// explorer does, in the preview tab.
    /// </summary>
    internal async Task OpenSearchMatchAsync(FolderSearchHit hit)
    {
        if (hit.Tab is { } tab)
        {
            if (_tabs.Contains(tab))
            {
                ShowTab(tab);
                tab.ShowSearchMatch(hit);
            }
            return;
        }
        if (Workspace is DriveWorkspace)
        {
            await OpenFromDriveAsync(hit.Path, preview: true);
            if (_appSession.FindDriveDocument(hit.Path) is { } drive)
            {
                drive.ShowSearchMatch(hit);
            }
            return;
        }
        await OpenFileHereAsync(hit.Path, preview: true);
        if (_appSession.FindDocument(hit.Path) is { } view)
        {
            view.ShowSearchMatch(hit);
        }
    }
}
