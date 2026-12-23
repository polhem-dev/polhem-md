using System.Text;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using PolhemMd.Credentials;
using PolhemMd.Documents;
using PolhemMd.GoogleDrive;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.UnitTests.GoogleDrive;
using PolhemMd.Views;
using PolhemMd.Workspaces;

namespace PolhemMd.UnitTests.Views;

public sealed class DriveWorkspaceTests : IDisposable
{
    private static readonly byte[] s_png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    private readonly TempDirectory _temp = new();
    private readonly FakeDrive _drive = new();
    private readonly FakeDriveSignIn _signIn = new();
    private readonly InMemoryCredentialStore _store = FakeDrive.ConnectedStore();

    public void Dispose()
    {
        _drive.Dispose();
        _temp.Dispose();
    }

    [AvaloniaFact(DisplayName = "Open Google Drive Folder picks a folder, lists its Markdown files and subfolders, and remembers it")]
    public async Task OpensFolder()
    {
        _signIn.Authorize = (_, _) => Task.FromResult(FakeDriveSignIn.Authorized("d1"));
        Notes();
        var appSession = NewAppSession();
        var window = appSession.NewWindow();

        await window.Workbench.OpenDriveFolderAsync();

        Assert.Equal([DrivePick.Folder], _signIn.Picks);
        var entries = window.Workbench.Sidebar.Entries!;
        Assert.Equal(["sub", "notes.md"], entries.Select(e => e.Name));
        Assert.Equal("deep.md", Assert.Single(entries[0].Children).Name);
        Assert.Equal("f1", entries[1].FullPath);
        var workspace = Assert.IsType<DriveWorkspace>(window.Workbench.Sidebar.Workspace);
        Assert.Equal("Notes", workspace.FolderName);
        Assert.True(workspace.ContainsFolder("s1"));
        var saved = Assert.Single(appSession.Settings.RecentWorkspaces);
        Assert.Equal(("d1", "Notes"), (saved.DriveFolderId, saved.DriveFolderName));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A file of the Drive folder opens from the explorer, and belongs to the workspace")]
    public async Task OpensFile()
    {
        Notes();
        var (appSession, window) = await ListedAsync();

        await window.Workbench.OpenFromDriveAsync("f1", preview: true);

        var view = appSession.FindDriveDocument("f1")!;
        Assert.Equal("# Alpha\n", view.Document.Text);
        Assert.True(window.Workbench.Sidebar.Workspace!.Contains(view.Document));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A Drive folder with no Markdown file the app can see says why, and offers to import")]
    public async Task EmptyFolder()
    {
        _drive.Folder("d1", "Notes").Children("d1");
        var (_, window) = await ListedAsync();

        Assert.True(window.Workbench.Sidebar.ShowsDriveEmpty);
        Assert.Contains(Dialogs.All<TextBlock>(window.Workbench.Sidebar), t => t.Text == Loc.T(nameof(Strings.Sidebar_DriveEmptyText)) && t.IsEffectivelyVisible);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Cancelling the picker of New Google Drive Folder makes the folder at the root of My Drive, and opens it")]
    public async Task NewFolderAtRoot()
    {
        _signIn.Authorize = (_, _) => Task.FromResult(DriveAuthorization.Cancelled);
        _drive.On("POST files", FakeDrive.Item("n1", "Plans", DriveApp.FolderMimeType, null, "root"))
            .Folder("n1", "Plans").Children("n1");
        var appSession = NewAppSession();
        var window = appSession.NewWindow();

        var creating = window.Workbench.NewDriveFolderAsync();
        var dialog = await Dialogs.NextAsync(window);
        Assert.Contains(Dialogs.All<TextBlock>(dialog), t => t.Text == Loc.T(nameof(Strings.Drive_NewFolderAtRoot)));
        Dialogs.All<TextBox>(dialog).Single().Text = " Plans ";
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_Create)));
        await creating;

        var body = Encoding.UTF8.GetString(_drive.Requests.Single(r => r.Key == "POST files").Body!);
        Assert.Contains("\"name\":\"Plans\"", body, StringComparison.Ordinal);
        Assert.Contains("\"parents\":[\"root\"]", body, StringComparison.Ordinal);
        Assert.Equal("Plans", Assert.IsType<DriveWorkspace>(window.Workbench.Sidebar.Workspace).FolderName);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "New File in a Drive folder uploads an empty Markdown file there and opens it to write in")]
    public async Task NewFile()
    {
        _drive.Folder("d1", "Notes").Children("d1")
            .On("POST files upload", FakeDrive.Item("f9", "ideas.md", parent: "d1"))
            .Children("d1", FakeDrive.Item("f9", "ideas.md", parent: "d1"))
            .On("GET files/f9", FakeDrive.Item("f9", "ideas.md", parent: "d1")).Content("f9", "");
        var (appSession, window) = await ListedAsync();

        Assert.Null(await window.Workbench.Sidebar.CreateDriveFile!("ideas.md"));

        var body = Encoding.UTF8.GetString(_drive.Requests.Single(r => r.Key == "POST files upload").Body!);
        Assert.Contains("\"name\":\"ideas.md\"", body, StringComparison.Ordinal);
        Assert.Contains("\"parents\":[\"d1\"]", body, StringComparison.Ordinal);
        Assert.Equal("f9", Assert.Single(window.Workbench.Sidebar.Entries!).FullPath);
        Assert.Equal(DocumentMode.Edit, window.Workbench.Mode);
        Assert.Same(appSession.FindDriveDocument("f9"), window.Workbench.ActiveDocument);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Importing lists the folder again, and a file picked outside it opens in a tab with a message saying so")]
    public async Task ImportsOutside()
    {
        _drive.Folder("d1", "Notes").Children("d1")
            .Children("d1", FakeDrive.Item("f2", "old.md", parent: "d1"))
            .On("GET files/x1", FakeDrive.Item("x1", "elsewhere.md", parent: "other")).Content("x1", "# Elsewhere\n");
        var (appSession, window) = await ListedAsync();
        _signIn.Authorize = (_, _) => Task.FromResult(FakeDriveSignIn.Authorized("f2", "x1"));

        var importing = window.Workbench.ImportDriveFilesAsync();
        var dialog = await Dialogs.NextAsync(window);
        Assert.Contains(Dialogs.All<TextBlock>(dialog), t => t.Text == Loc.F(nameof(Strings.Drive_ImportedOutside), 1, "Notes"));
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_OK)));
        await importing;

        Assert.Equal(DrivePick.FilesAndFolders, _signIn.Picks[^1]);
        Assert.Equal("f2", Assert.Single(window.Workbench.Sidebar.Entries!).FullPath);
        Assert.Equal("# Elsewhere\n", appSession.FindDriveDocument("x1")!.Document.Text);
        Assert.False(window.Workbench.Sidebar.Workspace!.Contains(appSession.FindDriveDocument("x1")!.Document));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Searching a Drive folder reads each file once per revision, and a tab's changes not yet uploaded are what is searched")]
    public async Task Searches()
    {
        Notes();
        var (appSession, window) = await ListedAsync();

        await SearchAsync(window, "alpha");
        Assert.Equal(["f1"], window.Workbench.SearchPanel.Results().Select(r => r.FullPath));
        // Typing in the field may start a search of its own beside the one asked for, so only the later search is counted.
        var downloads = _drive.Keys.Count(k => k == "GET files/f1 media");
        await SearchAsync(window, "beta");
        Assert.Equal(["f3"], window.Workbench.SearchPanel.Results().Select(r => r.FullPath));
        Assert.Equal(downloads, _drive.Keys.Count(k => k == "GET files/f1 media"));

        await window.Workbench.OpenFromDriveAsync("f1", preview: false);
        appSession.FindDriveDocument("f1")!.Editor.Markdown = "# Gamma\n";
        await SearchAsync(window, "gamma");
        Assert.Equal(["f1"], window.Workbench.SearchPanel.Results().Select(r => r.FullPath));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "An image pasted into a Drive file is uploaded to a new images folder beside it and linked")]
    public async Task UploadsImage()
    {
        _drive.On("GET files/f1", FakeDrive.Item("f1", "notes.md", parent: "d1")).Content("f1", "# Notes\n")
            .On("LIST d1 images", """{"files":[]}""")
            .On("POST files", FakeDrive.Item("i1", "images", DriveApp.FolderMimeType, null, "d1"))
            .Children("i1")
            .On("POST files upload", FakeDrive.Item("p1", "image-20261203-153012.png", "image/png", "rev1", "i1"));
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        Assert.Null(await window.Workbench.OpenDriveFileAsync("f1"));
        window.Workbench.ActiveDocument.ImageTime = () => new DateTime(2026, 12, 3, 15, 30, 12, DateTimeKind.Local);
        window.Workbench.ActiveDocument.Editor.CaretOffset = "# Notes\n".Length;

        await window.Workbench.ActiveDocument.AddImagesAsync([(null, s_png)]);

        Assert.Contains("\"parents\":[\"d1\"]", Encoding.UTF8.GetString(_drive.Requests.Single(r => r.Key == "POST files").Body!), StringComparison.Ordinal);
        var upload = _drive.Requests.Single(r => r.Key == "POST files upload").Body!;
        Assert.Contains("\"parents\":[\"i1\"]", Encoding.UTF8.GetString(upload), StringComparison.Ordinal);
        Assert.Contains("![image-20261203-153012](images/image-20261203-153012.png)", window.Workbench.ActiveDocument.Editor.Markdown, StringComparison.Ordinal);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "An image beside a Drive file is read by its relative path, in any images folder of that name, and one the app cannot reach or outside the file's folder gives nothing")]
    public async Task ReadsImage()
    {
        _drive.Children(
                "d1 images",
                FakeDrive.Item("i0", "images", DriveApp.FolderMimeType, null, "d1"),
                FakeDrive.Item("i1", "images", DriveApp.FolderMimeType, null, "d1"))
            .Children("i0 chart.png")
            .Children("i0 gone.png")
            .Children("i1 gone.png")
            .Children("i1 chart.png", FakeDrive.Item("p1", "chart.png", "image/png", "rev1", "i1"))
            .Children("d2 images", FakeDrive.Item("i1", "images", DriveApp.FolderMimeType, null, "d1"))
            .On("GET files/p1 media", System.Net.HttpStatusCode.OK, s_png, "image/png");
        var reader = new DriveImageReader(NewAppSession().DriveClient, "d1");
        var token = TestContext.Current.CancellationToken;

        var image = await reader.ReadAsync(new Uri(DriveImageReader.FolderAddress("d1"), "images/chart.png"), token);
        var missing = await reader.ReadAsync(new Uri(DriveImageReader.FolderAddress("d1"), "images/gone.png"), token);
        var above = await reader.ReadAsync(new Uri(DriveImageReader.FolderAddress("d1"), "../d2/images/chart.png"), token);

        Assert.Equal(s_png, image!.Data.ToArray());
        Assert.Null(missing);
        Assert.Null(above);
        Assert.DoesNotContain("LIST d2 images", _drive.Keys);
    }

    [AvaloniaFact(DisplayName = "A recent Drive folder opens again, and one Drive no longer has is said so and leaves the list")]
    public async Task Recent()
    {
        Notes();
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        var found = new SavedWorkspace { DriveFolderId = "d1", DriveFolderName = "Notes" };
        var gone = new SavedWorkspace { DriveFolderId = "gone", DriveFolderName = "Old" };
        appSession.Settings.RecentWorkspaces.AddRange([found, gone]);

        await appSession.OpenRecentWorkspaceAsync(found, window.Workbench);
        Assert.Equal("d1", Assert.IsType<DriveWorkspace>(window.Workbench.Sidebar.Workspace).FolderId);

        var opening = appSession.OpenRecentWorkspaceAsync(gone, window.Workbench);
        var dialog = await Dialogs.NextAsync(window);
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_OK)));
        await opening;

        Assert.DoesNotContain(appSession.Settings.RecentWorkspaces, w => w.DriveFolderId == "gone");
        Assert.Equal(0, _signIn.BrowserOpened);
        window.Close();
    }

    // A folder "Notes" with notes.md, and a subfolder "sub" with deep.md.
    private void Notes() =>
        _drive.Folder("d1", "Notes")
            .Children(
                "d1",
                FakeDrive.Item("f1", "notes.md", parent: "d1"),
                FakeDrive.Item("s1", "sub", DriveApp.FolderMimeType, null, "d1"),
                FakeDrive.Item("t1", "todo.txt", "text/plain", "rev1", "d1"))
            .Children("s1", FakeDrive.Item("f3", "deep.md", parent: "s1"))
            .On("GET files/f1", FakeDrive.Item("f1", "notes.md", parent: "d1"))
            .Content("f1", "# Alpha\n")
            .Content("f3", "beta\n");

    private static async Task SearchAsync(DocumentWindow window, string query)
    {
        window.Workbench.SearchPanel.FocusField(query);
        window.Workbench.SearchPanel.Search();
        await FolderSearchPanelTests.SearchDoneAsync(window.Workbench.SearchPanel);
    }

    private async Task<(AppSession AppSession, DocumentWindow Window)> ListedAsync()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        Assert.Null(await window.Workbench.ListDriveFolderAsync("d1"));
        return (appSession, window);
    }

    private AppSession NewAppSession()
    {
        var credentials = Task.FromResult<ICredentialStore>(_store);
        var appSession = new AppSession(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), credentials)
        {
            Http = new HttpClient(_drive, disposeHandler: false),
        };
        appSession.Settings.Mode = DocumentMode.Edit;
        appSession.DriveSession = new DriveSession(credentials, _signIn, TimeProvider.System);
        return appSession;
    }
}
