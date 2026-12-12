using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Views;
using PolhemMd.Workspaces;

namespace PolhemMd.UnitTests.Views;

public sealed class WorkspaceWindowTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "A folder opened as the workspace is named in the explorer, the status bar and the window's title")]
    public async Task NamesFolder()
    {
        var a = _temp.File("notes/a.md", "a");
        var window = NewAppSession().NewWindow();

        Assert.True(await window.Workbench.OpenFolderWorkspaceAsync(Path.Combine(_temp.Path, "notes")));
        await window.Workbench.OpenFileHereAsync(a, preview: false);

        Assert.IsType<FolderWorkspace>(window.Workbench.Workspace);
        Assert.Equal("notes", window.Workbench.FolderPlaceText);
        Assert.Contains("a.md — notes", window.Title, StringComparison.Ordinal);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Opening another folder closes the tabs of the one before and keeps those from elsewhere")]
    public async Task ReplacesFolder()
    {
        var (a, b, outside) = (_temp.File("one/a.md", "a"), _temp.File("one/sub/b.md", "b"), _temp.File("c.md", "c"));
        _temp.File("two/d.md", "d");
        var window = NewAppSession().NewWindow();
        await window.Workbench.OpenFolderWorkspaceAsync(Path.Combine(_temp.Path, "one"));
        foreach (var path in new[] { a, b, outside })
        {
            await window.Workbench.OpenFileHereAsync(path, preview: false);
        }

        Assert.True(await window.Workbench.OpenFolderWorkspaceAsync(Path.Combine(_temp.Path, "two")));

        Assert.Equal([Path.GetFullPath(outside)], window.Workbench.Tabs.Select(t => t.DocumentPath));
        Assert.Equal(Path.GetFullPath(Path.Combine(_temp.Path, "two")), window.Workbench.Sidebar.Folder);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Opening the folder open already keeps its tabs")]
    public async Task SameFolderKeepsTabs()
    {
        var a = _temp.File("one/a.md", "a");
        var window = NewAppSession().NewWindow();
        await window.Workbench.OpenFolderWorkspaceAsync(Path.Combine(_temp.Path, "one"));
        await window.Workbench.OpenFileHereAsync(a, preview: false);

        Assert.True(await window.Workbench.OpenFolderWorkspaceAsync(Path.Combine(_temp.Path, "one") + Path.DirectorySeparatorChar));

        Assert.Equal([Path.GetFullPath(a)], window.Workbench.Tabs.Select(t => t.DocumentPath));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Cancelling the question about a tab's changes leaves the workspace and every tab as they were")]
    public async Task CancelKeepsWorkspace()
    {
        var (a, b) = (_temp.File("one/a.md", "a"), _temp.File("one/b.md", "b"));
        var appSession = NewAppSession();
        appSession.Settings.AutoSave = false;
        var window = appSession.NewWindow();
        window.Show();
        await window.Workbench.OpenFolderWorkspaceAsync(Path.Combine(_temp.Path, "one"));
        await window.Workbench.OpenFileHereAsync(a, preview: false);
        await window.Workbench.OpenFileHereAsync(b, preview: false);
        window.Workbench.Tabs[0].Editor.Replace(1, 0, "!");
        Dispatcher.UIThread.RunJobs();

        var closing = window.Workbench.CloseWorkspaceAsync();
        var dialog = await Dialogs.NextAsync(window);
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_Cancel)));

        Assert.False(await closing);
        Assert.Equal(2, window.Workbench.Tabs.Count);
        Assert.Equal(Path.GetFullPath(Path.Combine(_temp.Path, "one")), window.Workbench.Sidebar.Folder);
        window.Workbench.Tabs[0].Editor.Markdown = "a";
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Closing the workspace closes its tabs, after Don't Save, and leaves the explorer empty; a document from elsewhere stays")]
    public async Task ClosesWorkspace()
    {
        var (a, outside) = (_temp.File("one/a.md", "a"), _temp.File("c.md", "c"));
        var appSession = NewAppSession();
        appSession.Settings.AutoSave = false;
        var window = appSession.NewWindow();
        window.Show();
        await window.Workbench.OpenFolderWorkspaceAsync(Path.Combine(_temp.Path, "one"));
        await window.Workbench.OpenFileHereAsync(a, preview: false);
        await window.Workbench.OpenFileHereAsync(outside, preview: false);
        window.Workbench.Tabs[0].Editor.Replace(1, 0, "!");
        Dispatcher.UIThread.RunJobs();

        var closing = window.Workbench.CloseWorkspaceAsync();
        var dialog = await Dialogs.NextAsync(window);
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_DontSave)));

        Assert.True(await closing);
        Assert.Null(window.Workbench.Workspace);
        Assert.Null(window.Workbench.FolderPlaceText);
        Assert.Equal([Path.GetFullPath(outside)], window.Workbench.Tabs.Select(t => t.DocumentPath));
        Assert.Equal("a", await File.ReadAllTextAsync(a, TestContext.Current.CancellationToken));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The last tab of a workspace closed leaves a new, empty document")]
    public async Task LastTabLeavesEmpty()
    {
        var a = _temp.File("one/a.md", "a");
        var window = NewAppSession().NewWindow();
        await window.Workbench.OpenFolderWorkspaceAsync(Path.Combine(_temp.Path, "one"));
        await window.Workbench.OpenFileHereAsync(a, preview: false);

        Assert.True(await window.Workbench.CloseWorkspaceAsync());

        Assert.True(Assert.Single(window.Workbench.Tabs).IsBlank);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The empty explorer offers to open a folder or a GitHub repository")]
    public void EmptyOffersBoth()
    {
        var window = NewAppSession().NewWindow();
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var buttons = Dialogs.All<Avalonia.Controls.Button>(window.Workbench.Sidebar).Where(b => b.IsEffectivelyVisible).Select(b => Avalonia.Automation.AutomationProperties.GetName(b) ?? b.Content as string).ToList();

        Assert.Contains(Loc.T(nameof(Strings.MenuItem_OpenFolder)), buttons);
        Assert.Contains(Loc.T(nameof(Strings.MenuItem_OpenGitHubRepository)), buttons);
        window.Close();
    }

    private AppSession NewAppSession()
    {
        var appSession = new AppSession(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        appSession.Settings.Mode = DocumentMode.Edit;
        return appSession;
    }
}
