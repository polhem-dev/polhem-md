using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class FolderSearchPanelTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "Without a workspace, Find in Folder searches the open tabs, with no choice of scope and a hint to open a folder or a repository")]
    public async Task SearchesTabsWithoutWorkspace()
    {
        var path = _temp.File("a.md", "one word");
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await window.Workbench.OpenFileHereAsync(path, preview: false);

        window.Workbench.FindInFolder();
        await SearchAsync(window, "word");

        Assert.Equal(DocumentWorkbench.PanelSearch, window.Workbench.Panel);
        Assert.Equal(DocumentWorkbench.PanelSearch, window.Workbench.ActivityBar.Marked);
        Assert.Equal(SearchScope.OpenTabs, window.Workbench.SearchPanel.Scope);
        Assert.False(window.Workbench.SearchPanel.OffersScopes);
        Assert.Equal(Loc.F(nameof(Strings.Search_OpenTabs), 1), window.Workbench.SearchPanel.ScopeText);
        Assert.Equal(Loc.T(nameof(Strings.Search_NoWorkspaceHint)), window.Workbench.SearchPanel.Hint);
        Assert.Single(window.Workbench.SearchPanel.Results());
        Assert.Equal(Loc.F(nameof(Strings.Search_WithUnsaved), Loc.T(nameof(Strings.Search_SummaryOne))), window.Workbench.SearchPanel.Status);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "With a folder, the scope line names it and offers the open tabs, which take in a document from outside the folder and its unsaved text")]
    public async Task SwitchesToTabs()
    {
        _temp.File("a.md", "word in the folder");
        _temp.File("b.md", "word not open");
        var outside = Path.Combine(_temp.Path, "..", Path.GetFileName(_temp.Path) + "-outside.md");
        File.WriteAllText(outside, "nothing");
        try
        {
            var (appSession, window) = WithFolder();
            appSession.Settings.AutoSave = false;
            await window.Workbench.OpenFileHereAsync(Path.Combine(_temp.Path, "a.md"), preview: false);
            await window.Workbench.OpenFileHereAsync(outside, preview: false);
            window.Workbench.ActiveDocument.Editor.Markdown = "a word typed";
            Dispatcher.UIThread.RunJobs();
            await SearchAsync(window, "word");
            Assert.Equal(SearchScope.Workspace, window.Workbench.SearchPanel.Scope);
            Assert.True(window.Workbench.SearchPanel.OffersScopes);
            Assert.Equal(Path.GetFileName(_temp.Path), window.Workbench.SearchPanel.ScopeText);
            Assert.Null(window.Workbench.SearchPanel.Hint);
            Assert.Equal(2, window.Workbench.SearchPanel.Results().Count);

            window.Workbench.SearchPanel.SetScope(SearchScope.OpenTabs);
            await SearchDoneAsync(window.Workbench.SearchPanel);

            Assert.Equal(Loc.F(nameof(Strings.Search_OpenTabs), 2), window.Workbench.SearchPanel.ScopeText);
            Assert.Equal(["word in the folder", "a word typed"], window.Workbench.SearchPanel.Results().Select(r => r.Matches[0].LineText));

            // Choosing a match of a tab shows that tab.
            window.Workbench.ShowTab(window.Workbench.Tabs[1]);
            window.Workbench.SearchPanel.Choose(window.Workbench.SearchPanel.Results()[0], window.Workbench.SearchPanel.Results()[0].Matches[0]);
            await WaitForAsync(() => window.Workbench.ActiveDocument == window.Workbench.Tabs[0]);
            window.Workbench.Tabs[1].Editor.Markdown = "nothing";
            CloseAll(appSession);
        }
        finally
        {
            File.Delete(outside);
        }
    }

    [AvaloniaFact(DisplayName = "The scope chosen is kept while the workspace stays, and goes back to the workspace when another folder opens")]
    public async Task ScopeResets()
    {
        _temp.File("one/a.md", "a");
        _temp.File("two/b.md", "b");
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await window.Workbench.OpenFolderWorkspaceAsync(Path.Combine(_temp.Path, "one"));
        window.Workbench.SearchPanel.SetScope(SearchScope.OpenTabs);

        window.Workbench.Sidebar.Refresh();
        Assert.Equal(SearchScope.OpenTabs, window.Workbench.SearchPanel.Scope);

        await window.Workbench.OpenFolderWorkspaceAsync(Path.Combine(_temp.Path, "two"));
        Assert.Equal(SearchScope.Workspace, window.Workbench.SearchPanel.Scope);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A search lists the files with matches and counts them, and says when there are none")]
    public async Task ListsResults()
    {
        _temp.File(Path.Combine("docs", "guide.md"), "Install it\nthen install more");
        _temp.File("README.md", "# Install");
        _temp.File("other.md", "nothing");
        var (appSession, window) = WithFolder();

        await SearchAsync(window, "install");

        Assert.Equal(["guide.md", "README.md"], window.Workbench.SearchPanel.Results().Select(r => Path.GetFileName(r.FullPath)));
        Assert.Equal("3 matches in 2 files", window.Workbench.SearchPanel.Status);

        window.Workbench.SearchPanel.MatchCase = true;
        await SearchDoneAsync(window.Workbench.SearchPanel);
        Assert.Equal("1 match in 1 file", window.Workbench.SearchPanel.Status);

        await SearchAsync(window, "absent");
        Assert.Empty(window.Workbench.SearchPanel.Results());
        Assert.Equal("No results", window.Workbench.SearchPanel.Status);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A file open with changes not saved is searched as its tab holds it")]
    public async Task SearchesUnsavedText()
    {
        var path = _temp.File("a.md", "old words");
        var (appSession, window) = WithFolder();
        appSession.Settings.AutoSave = false;
        await window.Workbench.OpenFileHereAsync(path, preview: false);
        window.Workbench.ActiveDocument.Editor.Markdown = "new words";
        Dispatcher.UIThread.RunJobs();

        await SearchAsync(window, "new");

        Assert.Equal("new words", Assert.Single(Assert.Single(window.Workbench.SearchPanel.Results()).Matches).LineText);
        window.Workbench.ActiveDocument.Editor.Markdown = "old words";
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "In Edit a match chosen opens its file in the preview tab with the match selected")]
    public async Task OpensMatchInEdit()
    {
        _temp.File("a.md", "first\nsecond target here\ntarget again");
        var (appSession, window) = WithFolder();
        await SearchAsync(window, "TARGET");
        var file = Assert.Single(window.Workbench.SearchPanel.Results());

        window.Workbench.SearchPanel.Choose(file, file.Matches[1]);
        await WaitForAsync(() => window.Workbench.ActiveDocument.DocumentPath is not null);
        Dispatcher.UIThread.RunJobs();

        var view = window.Workbench.ActiveDocument;
        Assert.True(view.IsPreview);
        Assert.Equal(file.Matches[1].Offset, view.Editor.SelectionStart);
        Assert.Equal("target", view.Editor.SelectedText);
        Assert.Equal("TARGET", window.Workbench.SearchPanel.Query);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "In Edit a match far down a file just opened shows near the top, with the lines ahead of it, however long the lines above wrap")]
    public async Task ScrollsMatchIntoView()
    {
        var paragraph = string.Join(' ', Enumerable.Repeat("A long line that wraps in the editor several times over.", 12));
        var lines = Enumerable.Repeat(paragraph, 120).Append("the target line").Append(paragraph);
        _temp.File("a.md", string.Join('\n', lines));
        var (appSession, window) = WithFolder();
        await SearchAsync(window, "target");
        var file = Assert.Single(window.Workbench.SearchPanel.Results());

        window.Workbench.SearchPanel.Choose(file, file.Matches[0]);
        await WaitForAsync(() => window.Workbench.ActiveDocument.DocumentPath is not null);
        Dispatcher.UIThread.RunJobs();

        // The top of the view is within the lines just ahead of the match: the two asked for, and part of the one before
        // them, as laying out the lines in view moves them by a few pixels.
        var match = file.Matches[0];
        var threeLinesAhead = match.Offset - match.Column - (3 * (paragraph.Length + 1));
        Assert.InRange(window.Workbench.ActiveDocument.Editor.FirstVisibleSourceOffset, threeLinesAhead, match.Offset);
        Assert.Equal("target", window.Workbench.ActiveDocument.Editor.SelectedText);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "In Read a match chosen is the preview's current find match")]
    public async Task OpensMatchInRead()
    {
        _temp.File("a.md", "One apple.\n\nTwo apple and apple.");
        var (appSession, window) = WithFolder();
        window.Workbench.SetMode(DocumentMode.Read);
        await SearchAsync(window, "apple");
        var file = Assert.Single(window.Workbench.SearchPanel.Results());

        window.Workbench.SearchPanel.Choose(file, file.Matches[2]);
        await WaitForAsync(() => window.Workbench.ActiveDocument.DocumentPath is not null);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal((3, 3), window.Workbench.ActiveDocument.PreviewFind);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "In Read the match chosen is gone to again while the preview changes its height, until the user types")]
    public async Task KeepsMatchInViewInRead()
    {
        var paragraph = string.Join(' ', Enumerable.Repeat("A long paragraph that wraps in the preview.", 20));
        var paragraphs = Enumerable.Repeat(paragraph, 30).Concat(["One apple.", "Two apple.", "Three apple."]);
        _temp.File("a.md", string.Join("\n\n", paragraphs));
        var (appSession, window) = WithFolder();
        window.Workbench.SetMode(DocumentMode.Read);
        await SearchAsync(window, "apple");
        var file = Assert.Single(window.Workbench.SearchPanel.Results());
        window.Workbench.SearchPanel.Choose(file, file.Matches[1]);
        await WaitForAsync(() => window.Workbench.ActiveDocument.DocumentPath is not null);
        Dispatcher.UIThread.RunJobs();
        var view = window.Workbench.ActiveDocument;
        Assert.Equal((2, 3), view.PreviewFind);

        // Another match is current, as if the user had stepped there; the preview growing goes back to the one chosen.
        view.Viewer.FindNext();
        window.Width -= 200;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((2, 3), view.PreviewFind);

        // Once the user types, the preview is theirs.
        view.RaiseEvent(new Avalonia.Input.KeyEventArgs { RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent, Key = Avalonia.Input.Key.A });
        view.Viewer.FindNext();
        window.Width += 200;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((3, 3), view.PreviewFind);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "In Read a match the preview does not show as text, such as one in a link's address, is scrolled to by its place")]
    public async Task ScrollsToMatchOutsideRenderedText()
    {
        _temp.File("a.md", "See [the notes](apple.md).\n\nOne apple.");
        var (appSession, window) = WithFolder();
        window.Workbench.SetMode(DocumentMode.Read);
        await SearchAsync(window, "apple");
        var file = Assert.Single(window.Workbench.SearchPanel.Results());
        Assert.Equal(2, file.Matches.Count);

        window.Workbench.SearchPanel.Choose(file, file.Matches[0]);
        await WaitForAsync(() => window.Workbench.ActiveDocument.DocumentPath is not null);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(1, window.Workbench.ActiveDocument.PreviewFind.Count);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "The search runs again when the folder's files change")]
    public async Task RunsAgainOnFolderChange()
    {
        _temp.File("a.md", "word");
        var (appSession, window) = WithFolder();
        await SearchAsync(window, "word");
        Assert.Single(window.Workbench.SearchPanel.Results());

        _temp.File("b.md", "word");
        window.Workbench.Sidebar.Refresh();
        await SearchDoneAsync(window.Workbench.SearchPanel);

        Assert.Equal(2, window.Workbench.SearchPanel.Results().Count);
        CloseAll(appSession);
    }

    private (AppSession AppSession, DocumentWindow Window) WithFolder()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.Workbench.ShowFolder(_temp.Path);
        window.Workbench.ShowPanel(DocumentWorkbench.PanelSearch);
        return (appSession, window);
    }

    private static async Task SearchAsync(DocumentWindow window, string query)
    {
        window.Workbench.SearchPanel.FocusField(query);
        window.Workbench.SearchPanel.Search();
        await SearchDoneAsync(window.Workbench.SearchPanel);
    }

    /// <summary>
    /// Waits for the search whose results stay. A search that starts while another runs, as when the folder is read again
    /// or a tab's text changes, cancels it: the cancelled one ends without results.
    /// </summary>
    internal static async Task SearchDoneAsync(FolderSearchPanel panel)
    {
        Task running;
        do
        {
            running = panel.Running;
            await running;
        }
        while (running != panel.Running);
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (var i = 0; i < 100 && !condition(); i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(10);
        }
        Assert.True(condition());
    }

    private AppSession NewAppSession()
    {
        var appSession = new AppSession(
            new SettingsStore(Path.Combine(_temp.Path, ".settings", "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        appSession.Settings.Mode = DocumentMode.Edit;
        return appSession;
    }

    private static void CloseAll(AppSession appSession)
    {
        foreach (var window in appSession.Windows.ToList())
        {
            window.Close();
        }
    }
}
