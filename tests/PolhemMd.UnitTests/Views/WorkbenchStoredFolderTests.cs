using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using PolhemMd.Folders;
using PolhemMd.Credentials;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.UnitTests.Folders;
using PolhemMd.Views;
using PolhemMd.Workspaces;

namespace PolhemMd.UnitTests.Views;

/// <summary>
/// Folders handed over without a path, as a browser hands one over, in the workbench's explorer
/// (polhem-dev/polhem-md#336).
/// </summary>
public sealed class WorkbenchStoredFolderTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "A folder handed over without a path lists its Markdown files in the explorer and is remembered by its bookmark")]
    public async Task Lists()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        var folder = Notes();

        Assert.True(await window.Workbench.ListStoredFolderAsync(folder));

        var entries = window.Workbench.Sidebar.Stored!.Entries;
        Assert.Equal(["sub", "alpha.md"], entries.Select(e => e.Name));
        Assert.Equal("beta.md", Assert.Single(entries[0].Children).Name);
        var workspace = Assert.IsType<StoredFolderWorkspace>(window.Workbench.Sidebar.Workspace);
        Assert.Equal("notes", workspace.Name);
        var saved = Assert.Single(appSession.Settings.RecentWorkspaces);
        Assert.Equal(("bookmark:notes", "notes"), (saved.StoredFolderBookmark, saved.StoredFolderName));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A file of the folder opens from the explorer in a tab, belongs to the workspace and is selected; opening it again shows that tab")]
    public async Task OpensFile()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        Assert.True(await window.Workbench.ListStoredFolderAsync(Notes()));

        await window.Workbench.OpenFromStoredAsync("web://notes/alpha.md", preview: false);
        var tabs = window.Workbench.Tabs.Count;
        await window.Workbench.OpenFromStoredAsync("web://notes/alpha.md", preview: true);

        var document = window.Workbench.ActiveDocument.Document;
        Assert.Equal("web://notes/alpha.md", document.Stored?.Key);
        Assert.True(window.Workbench.Sidebar.Workspace!.Contains(document));
        Assert.Equal("web://notes/alpha.md", window.Workbench.Sidebar.SelectedPath);
        Assert.Equal(tabs, window.Workbench.Tabs.Count);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Refresh lists the folder again, showing a file added since")]
    public async Task Refreshes()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        var folder = Notes();
        Assert.True(await window.Workbench.ListStoredFolderAsync(folder));

        folder.File("gamma.md");
        await window.Workbench.RefreshStoredFolderAsync();

        Assert.Equal(["sub", "alpha.md", "gamma.md"], window.Workbench.Sidebar.Stored!.Entries.Select(e => e.Name));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "An empty file of the folder is not taken for a blank tab: it opens in a new tab, which stays, and in the preview tab")]
    public async Task EmptyFile()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        Assert.True(await window.Workbench.ListStoredFolderAsync(new MemoryStoredFolder("notes", "web://notes").File("empty.md").File("other.md", "# Other\n")));

        await window.Workbench.OpenFromStoredAsync("web://notes/other.md", preview: false);
        await window.Workbench.OpenFromStoredAsync("web://notes/empty.md", preview: false);
        Assert.Equal("web://notes/empty.md", window.Workbench.ActiveDocument.Document.Stored?.Key);
        Assert.False(window.Workbench.ActiveDocument.IsBlank);
        Assert.Contains(window.Workbench.Tabs, t => t.Document.Stored?.Key == "web://notes/other.md");

        await window.Workbench.CloseTabAsync(window.Workbench.ActiveDocument);
        await window.Workbench.OpenFromStoredAsync("web://notes/empty.md", preview: true);
        Assert.Equal("web://notes/empty.md", window.Workbench.ActiveDocument.Document.Stored?.Key);
        Assert.True(window.Workbench.ActiveDocument.IsPreview);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A file opened in the preview tab and then on its own keeps that tab, no longer as a preview")]
    public async Task KeepsPreview()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        Assert.True(await window.Workbench.ListStoredFolderAsync(new MemoryStoredFolder("notes", "web://notes").File("alpha.md", "# Alpha\n")));

        await window.Workbench.OpenFromStoredAsync("web://notes/alpha.md", preview: true);
        var preview = window.Workbench.ActiveDocument;
        Assert.True(preview.IsPreview);
        await window.Workbench.OpenFromStoredAsync("web://notes/alpha.md", preview: false);

        Assert.Same(preview, window.Workbench.ActiveDocument);
        Assert.False(preview.IsPreview);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Choosing a file in the explorer opens it, and the explorer's Refresh lists the folder again")]
    public async Task ExplorerActions()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        var folder = Notes();
        Assert.True(await window.Workbench.ListStoredFolderAsync(folder));
        var sidebar = window.Workbench.Sidebar;

        Dialogs.All<TreeView>(sidebar).Single().SelectedItem = sidebar.Stored!.Entries.Single(e => e.Name == "alpha.md");
        for (var i = 0; i < 200 && window.Workbench.ActiveDocument.Document.Stored is null; i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
        Assert.Equal("web://notes/alpha.md", window.Workbench.ActiveDocument.Document.Stored?.Key);

        folder.File("gamma.md");
        Dialogs.Click(Dialogs.All<Button>(sidebar).Single(b => ToolTip.GetTip(b) as string == Loc.T(nameof(Strings.Sidebar_Refresh))));
        for (var i = 0; i < 200 && sidebar.Stored!.Entries.Count < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
        Assert.Equal(["sub", "alpha.md", "gamma.md"], sidebar.Stored!.Entries.Select(e => e.Name));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Refreshing a folder that can no longer be listed says so, and the explorer keeps what it showed")]
    public async Task RefreshUnreadable()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        var folder = Notes();
        Assert.True(await window.Workbench.ListStoredFolderAsync(folder));

        folder.Fails = true;
        var refreshing = window.Workbench.RefreshStoredFolderAsync();
        var dialog = await Dialogs.NextAsync(window);
        Assert.Contains(Dialogs.All<TextBlock>(dialog), t => t.Text == Loc.T(nameof(Strings.Dialog_CannotOpenFolderTitle)));
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_OK)));
        await refreshing;

        Assert.Equal(["sub", "alpha.md"], window.Workbench.Sidebar.Stored!.Entries.Select(e => e.Name));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The recent list opens a picked folder again by its bookmark, and one that is gone says so and leaves the list")]
    public async Task Recent()
    {
        var notes = Path.Combine(_temp.Path, "notes");
        Directory.CreateDirectory(notes);
        File.WriteAllText(Path.Combine(notes, "alpha.md"), "# Alpha\n");
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        var picked = await window.StorageProvider.TryGetFolderFromPathAsync(new Uri(notes + Path.DirectorySeparatorChar));
        Assert.True(await window.Workbench.ListStoredFolderAsync(await StorageItemFolder.CreateAsync(picked!)));
        var saved = Assert.Single(appSession.Settings.RecentWorkspaces);
        Assert.NotNull(saved.StoredFolderBookmark);
        await window.Workbench.CloseWorkspaceAsync();
        Assert.Null(window.Workbench.Sidebar.Stored);

        await window.Workbench.OpenRecentWorkspaceAsync(saved);
        Assert.Equal(["alpha.md"], window.Workbench.Sidebar.Stored!.Entries.Select(e => e.Name));
        await window.Workbench.CloseWorkspaceAsync();

        Directory.Delete(notes, recursive: true);
        var opening = window.Workbench.OpenRecentWorkspaceAsync(saved);
        var dialog = await Dialogs.NextAsync(window);
        Assert.Contains(Dialogs.All<TextBlock>(dialog), t => t.Text == Loc.F(nameof(Strings.Workspace_StoredFolderGone), "notes"));
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_OK)));
        await opening;

        Assert.Empty(appSession.Settings.RecentWorkspaces);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A folder that cannot be listed says so, and the explorer stays as it was")]
    public async Task Unreadable()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        var folder = new MemoryStoredFolder("notes", "web://notes", "bookmark:notes") { Fails = true };

        var listing = window.Workbench.ListStoredFolderAsync(folder);
        var dialog = await Dialogs.NextAsync(window);
        Assert.Contains(Dialogs.All<Avalonia.Controls.TextBlock>(dialog), t => t.Text == Loc.T(nameof(Strings.Dialog_CannotOpenFolderTitle)));
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_OK)));

        Assert.False(await listing);
        Assert.Null(window.Workbench.Sidebar.Workspace);
        Assert.Empty(appSession.Settings.RecentWorkspaces);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Where the system cannot pick a folder, as Safari and Firefox cannot, opening one says so and opens nothing")]
    public async Task CannotPickFolder()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        Assert.False(window.StorageProvider.CanPickFolder);

        var opening = window.Workbench.OpenFolderAsync();
        var dialog = await Dialogs.NextAsync(window);
        Assert.Contains(Dialogs.All<Avalonia.Controls.TextBlock>(dialog), t => t.Text == Loc.T(nameof(Strings.Dialog_CannotPickFolder)));
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_OK)));
        await opening;

        Assert.Null(window.Workbench.Sidebar.Workspace);
        Assert.Empty(appSession.Settings.RecentWorkspaces);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Opening another workspace replaces the folder in the explorer")]
    public async Task Replaced()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        Assert.True(await window.Workbench.ListStoredFolderAsync(Notes()));
        var other = Path.Combine(_temp.Path, "other");
        Directory.CreateDirectory(other);
        File.WriteAllText(Path.Combine(other, "a.md"), "# A\n");

        Assert.True(await window.Workbench.OpenFolderWorkspaceAsync(other));

        Assert.Null(window.Workbench.Sidebar.Stored);
        Assert.IsType<FolderWorkspace>(window.Workbench.Sidebar.Workspace);
        window.Close();
    }

    private static MemoryStoredFolder Notes()
    {
        var folder = new MemoryStoredFolder("notes", "web://notes", "bookmark:notes").File("alpha.md").File("pic.png");
        folder.Folder("sub").File("beta.md");
        return folder;
    }

    private AppSession NewAppSession()
    {
        var appSession = new AppSession(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()))
        {
            // No test reaches the web.
            Http = new FakeHttpHandler().Client(),
        };
        appSession.Settings.Mode = DocumentMode.Edit;
        return appSession;
    }
}
