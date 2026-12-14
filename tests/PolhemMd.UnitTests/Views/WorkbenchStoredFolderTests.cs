using Avalonia.Headless.XUnit;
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
