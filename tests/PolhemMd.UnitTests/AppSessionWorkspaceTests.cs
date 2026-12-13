using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.UnitTests.Views;
using PolhemMd.Views;
using PolhemMd.Workspaces;

namespace PolhemMd.UnitTests;

/// <summary>Where a window's workspace comes from: the recent list, the last run, and what earlier versions kept.</summary>
public sealed class AppSessionWorkspaceTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "The desktop reads a picked file at its own path")]
    public async Task PickedFileByPath()
    {
        var file = _temp.File("notes.md", "# Notes\n");
        var window = new Window();
        window.Show();
        var picked = await window.StorageProvider.TryGetFileFromPathAsync(new Uri(file));

        Assert.NotNull(picked);
        Assert.Equal(file, await NewAppSession().PathOfPickedAsync(picked));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A new window opens without a workspace, whatever was opened before")]
    public void NewWindowEmpty()
    {
        _temp.File(Path.Combine("notes", "a.md"), "a");
        var appSession = NewAppSession();
        var other = appSession.NewWindow();
        other.Workbench.ShowFolder(Notes);

        var window = appSession.NewWindow();
        Dispatcher.UIThread.RunJobs();

        Assert.Null(window.Workbench.Workspace);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "The folder and repository earlier versions kept become recent workspaces, and are no longer kept that way")]
    public void MigratesLastWorkspace()
    {
        var appSession = NewAppSession();
        appSession.Settings.LastFolder = Notes;
        appSession.Settings.LastFolderBookmark = "bookmark";
        appSession.Settings.LastGitHubRepository = "o/r";
        appSession.Settings.LastGitHubBranch = "dev";

        var last = appSession.MigrateLastWorkspace();

        Assert.Equal(Notes, last?.Folder);
        var settings = NewAppSession().Settings;
        Assert.Equal([Notes, "o/r"], settings.RecentWorkspaces.Select(w => w.Folder ?? w.FullName));
        Assert.Equal(("bookmark", "dev"), (settings.RecentWorkspaces[0].Bookmark, settings.RecentWorkspaces[1].Branch));
        Assert.Null(settings.LastFolder);
        Assert.Null(settings.LastGitHubRepository);
        Assert.Null(NewAppSession().MigrateLastWorkspace());
    }

    [AvaloniaFact(DisplayName = "On the first run after the change, the first window opens the folder earlier versions kept, once it is up")]
    public async Task StartOpensMigratedFolder()
    {
        _temp.File(Path.Combine("notes", "a.md"), "a");
        var appSession = NewAppSession();
        appSession.Settings.LastFolder = Notes;

        await appSession.StartAsync([]);
        var window = Assert.Single(appSession.Windows);
        Assert.Null(window.Workbench.Workspace);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(new FolderWorkspace(Notes), window.Workbench.Workspace);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A window opens its workspace again in the next run, without the sidebar it had hidden")]
    public async Task RestoresWorkspace()
    {
        _temp.File(Path.Combine("notes", "a.md"), "a");
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await window.Workbench.OpenFolderWorkspaceAsync(Notes);
        window.Workbench.ActivityBar.Pick(DocumentWorkbench.PanelFiles);
        Assert.False(window.Workbench.ShowsSidebar);

        appSession.OnQuitting();
        CloseAll(appSession);
        var next = NewAppSession();
        await next.RestoreWindowsAsync();

        var restored = Assert.Single(next.Windows);
        // The folder is found through its bookmark, which gives its real path.
        Assert.Equal("notes", Assert.IsType<FolderWorkspace>(restored.Workbench.Workspace).Name);
        Assert.False(restored.Workbench.ShowsSidebar);
        CloseAll(next);
    }

    [AvaloniaFact(DisplayName = "Open Recent lists the workspaces above the documents, and opens the one picked in the window")]
    public async Task OpenRecentLists()
    {
        var a = _temp.File(Path.Combine("notes", "a.md"), "a");
        _temp.File(Path.Combine("other", "b.md"), "b");
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await window.Workbench.OpenFolderWorkspaceAsync(Path.Combine(_temp.Path, "other"));
        await window.Workbench.OpenFolderWorkspaceAsync(Notes);
        await window.Workbench.OpenFileHereAsync(a, preview: false);

        var items = RecentMenu(window).Menu!.Items;
        var headers = items.Select(i => (i as NativeMenuItem)?.Header ?? "-").ToList();
        var parent = Path.GetFileName(_temp.Path);
        Assert.Equal([$"notes — {parent}", $"other — {parent}", "-", "a.md", "-", Loc.T(nameof(Strings.MenuItem_ClearRecent))], headers);

        ((NativeMenuItem)items[1]).Command!.Execute(null);
        await UntilAsync(() => window.Workbench.Workspace is FolderWorkspace { Name: "other" });
        Assert.Equal(["other", "notes"], appSession.Settings.RecentWorkspaces.Select(w => Path.GetFileName(w.Folder)));
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A recent folder that is gone is said so and taken off the list")]
    public async Task GoneFolderRemoved()
    {
        var appSession = NewAppSession();
        var gone = new SavedWorkspace { Folder = Path.Combine(_temp.Path, "gone") };
        appSession.Settings.RecentWorkspaces = [gone];
        var window = appSession.NewWindow();
        window.Show();

        var opening = appSession.OpenRecentWorkspaceAsync(gone, window.Workbench);
        var dialog = await Dialogs.NextAsync(window);
        Assert.Equal(Loc.T(nameof(Strings.Dialog_CannotOpenFolderTitle)), dialog.Title);
        Assert.Contains(Loc.F(nameof(Strings.Workspace_FolderGone), gone.Folder), Dialogs.All<TextBlock>(dialog).Select(t => t.Text));
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_OK)));
        await opening;

        Assert.Empty(appSession.Settings.RecentWorkspaces);
        Assert.Null(window.Workbench.Workspace);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "The welcome lists the latest recent workspaces, More… for the rest, and follows the list")]
    public void WelcomeLists()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        Assert.Empty(window.Workbench.ActiveDocument.WelcomeRecentNames());

        for (var i = 0; i < DocumentView.WelcomeRecentShown + 1; i++)
        {
            _temp.File(Path.Combine($"f{i}", "a.md"), "a");
            appSession.RememberWorkspace(new FolderWorkspace(Path.Combine(_temp.Path, $"f{i}")));
        }

        Assert.Equal(["f5", "f4", "f3", "f2", "f1", "…"], window.Workbench.ActiveDocument.WelcomeRecentNames());
        appSession.ClearRecent();
        Assert.Empty(window.Workbench.ActiveDocument.WelcomeRecentNames());
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A folder dropped on the window becomes its workspace")]
    public async Task DroppedFolderOpens()
    {
        _temp.File(Path.Combine("notes", "a.md"), "a");
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.Show();
        var folder = await window.StorageProvider.TryGetFolderFromPathAsync(new Uri(Notes));
        Assert.NotNull(folder);
        var data = new DataTransfer();
        data.Add(DataTransferItem.CreateFile(folder));

        var opening = window.Workbench.OpenDropped(data);
        Assert.NotNull(opening);
        await opening;

        Assert.Equal(new FolderWorkspace(Notes), window.Workbench.Workspace);
        CloseAll(appSession);
    }

    private string Notes => Path.GetFullPath(Path.Combine(_temp.Path, "notes"));

    private static NativeMenuItem RecentMenu(DocumentWindow window) =>
        NativeMenu.GetMenu(window)!.Items.OfType<NativeMenuItem>().SelectMany(i => i.Menu?.Items.OfType<NativeMenuItem>() ?? [])
            .Single(i => i.Header == Loc.T(nameof(Strings.MenuItem_OpenRecent)));

    private static async Task UntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 400 && !condition(); i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(5);
        }
        Assert.True(condition());
    }

    private static void CloseAll(AppSession appSession)
    {
        foreach (var window in appSession.Windows.ToList())
        {
            window.Close();
        }
    }

    private AppSession NewAppSession() =>
        new(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
}
