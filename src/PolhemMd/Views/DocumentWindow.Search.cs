using Avalonia.Input;
using PolhemMd.Settings;

namespace PolhemMd.Views;

/// <summary>The panel that searches the open folder, and opening the matches it finds (polhem-dev/polhem-md#121).</summary>
internal sealed partial class DocumentWindow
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
        var panel = new FolderSearchPanel(_appSession.UnsavedTexts);
        panel.OpenFolderRequested += (_, _) => _ = OpenFolderAsync();
        panel.MatchChosen += (_, hit) => _ = OpenSearchMatchAsync(hit);
        _sidebar.FolderChanged += (_, _) => panel.SetFolder(_sidebar.Folder, _sidebar.Entries);
        return panel;
    }

    /// <summary>Opens the file of a match the way a click in the sidebar does, in the preview tab, and goes to the match.</summary>
    internal async Task OpenSearchMatchAsync(FolderSearchHit hit)
    {
        await OpenFileHereAsync(hit.Path, preview: true);
        if (_appSession.FindDocument(hit.Path) is { } view)
        {
            view.ShowSearchMatch(hit);
        }
    }
}
