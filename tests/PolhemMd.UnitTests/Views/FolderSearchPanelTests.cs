using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class FolderSearchPanelTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "Find in Folder shows the search panel, which offers to open a folder while none is open")]
    public void ShowsPanelWithoutFolder()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();

        window.FindInFolder();

        Assert.Equal(DocumentWindow.PanelSearch, window.Panel);
        Assert.Equal(DocumentWindow.PanelSearch, window.ActivityBar.Marked);
        Assert.True(window.SearchPanel.ShowsNoFolder);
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

        Assert.Equal(["guide.md", "README.md"], window.SearchPanel.Results.Select(r => Path.GetFileName(r.FullPath)));
        Assert.Equal("3 matches in 2 files", window.SearchPanel.Status);

        window.SearchPanel.MatchCase = true;
        await window.SearchPanel.Running;
        Assert.Equal("1 match in 1 file", window.SearchPanel.Status);

        await SearchAsync(window, "absent");
        Assert.Empty(window.SearchPanel.Results);
        Assert.Equal("No results", window.SearchPanel.Status);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A file open with changes not saved is searched as its tab holds it")]
    public async Task SearchesUnsavedText()
    {
        var path = _temp.File("a.md", "old words");
        var (appSession, window) = WithFolder();
        appSession.Settings.AutoSave = false;
        await window.OpenFileHereAsync(path, preview: false);
        window.ActiveDocument.Editor.Markdown = "new words";
        Dispatcher.UIThread.RunJobs();

        await SearchAsync(window, "new");

        Assert.Equal("new words", Assert.Single(Assert.Single(window.SearchPanel.Results).Matches).LineText);
        window.ActiveDocument.Editor.Markdown = "old words";
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "In Edit a match chosen opens its file in the preview tab with the match selected")]
    public async Task OpensMatchInEdit()
    {
        _temp.File("a.md", "first\nsecond target here\ntarget again");
        var (appSession, window) = WithFolder();
        await SearchAsync(window, "TARGET");
        var file = Assert.Single(window.SearchPanel.Results);

        window.SearchPanel.Choose(file, file.Matches[1]);
        await WaitForAsync(() => window.ActiveDocument.DocumentPath is not null);
        Dispatcher.UIThread.RunJobs();

        var view = window.ActiveDocument;
        Assert.True(view.IsPreview);
        Assert.Equal(file.Matches[1].Offset, view.Editor.SelectionStart);
        Assert.Equal("target", view.Editor.SelectedText);
        Assert.Equal("TARGET", window.SearchPanel.Query);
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
        var file = Assert.Single(window.SearchPanel.Results);

        window.SearchPanel.Choose(file, file.Matches[0]);
        await WaitForAsync(() => window.ActiveDocument.DocumentPath is not null);
        Dispatcher.UIThread.RunJobs();

        // The top of the view is within the lines just ahead of the match: the two asked for, and part of the one before
        // them, as laying out the lines in view moves them by a few pixels.
        var match = file.Matches[0];
        var threeLinesAhead = match.Offset - match.Column - (3 * (paragraph.Length + 1));
        Assert.InRange(window.ActiveDocument.Editor.FirstVisibleSourceOffset, threeLinesAhead, match.Offset);
        Assert.Equal("target", window.ActiveDocument.Editor.SelectedText);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "In Read a match chosen is the preview's current find match")]
    public async Task OpensMatchInRead()
    {
        _temp.File("a.md", "One apple.\n\nTwo apple and apple.");
        var (appSession, window) = WithFolder();
        window.SetMode(DocumentMode.Read);
        await SearchAsync(window, "apple");
        var file = Assert.Single(window.SearchPanel.Results);

        window.SearchPanel.Choose(file, file.Matches[2]);
        await WaitForAsync(() => window.ActiveDocument.DocumentPath is not null);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal((3, 3), window.ActiveDocument.PreviewFind);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "In Read the match chosen is gone to again while the preview changes its height, until the user types")]
    public async Task KeepsMatchInViewInRead()
    {
        var paragraph = string.Join(' ', Enumerable.Repeat("A long paragraph that wraps in the preview.", 20));
        var paragraphs = Enumerable.Repeat(paragraph, 30).Concat(["One apple.", "Two apple.", "Three apple."]);
        _temp.File("a.md", string.Join("\n\n", paragraphs));
        var (appSession, window) = WithFolder();
        window.SetMode(DocumentMode.Read);
        await SearchAsync(window, "apple");
        var file = Assert.Single(window.SearchPanel.Results);
        window.SearchPanel.Choose(file, file.Matches[1]);
        await WaitForAsync(() => window.ActiveDocument.DocumentPath is not null);
        Dispatcher.UIThread.RunJobs();
        var view = window.ActiveDocument;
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
        window.SetMode(DocumentMode.Read);
        await SearchAsync(window, "apple");
        var file = Assert.Single(window.SearchPanel.Results);
        Assert.Equal(2, file.Matches.Count);

        window.SearchPanel.Choose(file, file.Matches[0]);
        await WaitForAsync(() => window.ActiveDocument.DocumentPath is not null);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(1, window.ActiveDocument.PreviewFind.Count);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "The search runs again when the folder's files change")]
    public async Task RunsAgainOnFolderChange()
    {
        _temp.File("a.md", "word");
        var (appSession, window) = WithFolder();
        await SearchAsync(window, "word");
        Assert.Single(window.SearchPanel.Results);

        _temp.File("b.md", "word");
        window.Sidebar.Refresh();
        await window.SearchPanel.Running;

        Assert.Equal(2, window.SearchPanel.Results.Count);
        CloseAll(appSession);
    }

    private (AppSession AppSession, DocumentWindow Window) WithFolder()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.ShowFolder(_temp.Path);
        window.ShowPanel(DocumentWindow.PanelSearch);
        return (appSession, window);
    }

    private static async Task SearchAsync(DocumentWindow window, string query)
    {
        window.SearchPanel.FocusField(query);
        window.SearchPanel.Search();
        await window.SearchPanel.Running;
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
