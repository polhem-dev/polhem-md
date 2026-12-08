using System.Net;
using System.Text;
using Avalonia.Headless.XUnit;
using PolhemMd.Credentials;
using PolhemMd.Documents;
using PolhemMd.GoogleDrive;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.UnitTests.GoogleDrive;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class DriveDocumentTests : IDisposable
{
    private const string Unavailable = """{"error":{"code":503,"message":"Backend Error"}}""";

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

    [AvaloniaFact(DisplayName = "Open Google Drive File connects and picks in one authorization, opens each file picked in a tab, and remembers them")]
    public async Task OpensPicked()
    {
        var store = new InMemoryCredentialStore();
        _signIn.Authorize = (_, _) => Task.FromResult(FakeDriveSignIn.Authorized("f1", "f2"));
        _drive.File("f1", "one.md", "rev1", "# One\n").File("f2", "two.md", "rev1", "# Two\n").Account("octo@example.com");
        var appSession = NewAppSession(store);
        var window = appSession.NewWindow();

        await window.OpenDriveFilesAsync();

        Assert.Equal("# One\n", appSession.FindDriveDocument("f1")!.Document.Text);
        Assert.Equal("# Two\n", appSession.FindDriveDocument("f2")!.Document.Text);
        Assert.Equal("two.md", window.ActiveDocument.Document.DisplayName);
        Assert.Equal([true], _signIn.Picks);
        Assert.Equal("octo@example.com", await appSession.DriveSession.AccountAsync());
        Assert.Contains(appSession.Settings.RecentDocuments, r => r.DriveFileId == "f1" && r.DriveFileName == "one.md");
        Assert.Contains(appSession.Settings.RecentDocuments, r => r.DriveFileId == "f2");
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Cancelling the picker opens nothing, says nothing and does not open the browser again")]
    public async Task PickerCancelled()
    {
        _signIn.Authorize = (_, _) => Task.FromResult(DriveAuthorization.Cancelled);
        var appSession = NewAppSession(new InMemoryCredentialStore());
        var window = appSession.NewWindow();

        await window.OpenDriveFilesAsync();
        await Dialogs.NoneAsync(window);

        Assert.Null(window.ActiveDocument.Document.Drive);
        Assert.Empty(window.OwnedWindows);
        Assert.Equal(1, _signIn.BrowserOpened);
        Assert.Empty(_drive.Requests);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Saving a Drive file uploads its text with its byte order mark, and the draft goes")]
    public async Task Uploads()
    {
        _drive.Metadata("f1", "notes.md", "rev1")
            .Content("f1", [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes("# Notes\n")])
            .Uploaded("f1", "notes.md", "rev2");
        var (appSession, window) = await OpenedAsync();
        window.ActiveDocument.Editor.Markdown = "# Notes\n\nMore.\n";

        Assert.True(await window.ActiveDocument.SaveAsync());

        Assert.Equal([0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes("# Notes\n\nMore.\n")], Assert.Single(_drive.Uploads("f1")));
        Assert.False(window.ActiveDocument.Document.IsDirty);
        Assert.Equal("rev2", window.ActiveDocument.Document.Drive!.File.Revision);
        Assert.Null(appSession.DriveDrafts.Load("f1"));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Losing the focus uploads the changes waiting for typing to pause")]
    public async Task UploadsOnLeaving()
    {
        _drive.File("f1", "notes.md", "rev1", "# Notes\n").Uploaded("f1", "notes.md", "rev2");
        var (_, window) = await OpenedAsync();
        window.ActiveDocument.Editor.Markdown = "# Notes\n\nMore.\n";

        window.ActiveDocument.FlushAutoSave();
        for (var i = 0; i < 400 && window.ActiveDocument.Document.IsDirty; i++)
        {
            await Task.Delay(5, TestContext.Current.CancellationToken);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        }

        Assert.Equal("# Notes\n\nMore.\n", Encoding.UTF8.GetString(Assert.Single(_drive.Uploads("f1"))));
        Assert.False(window.ActiveDocument.Document.IsDirty);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "With auto save off, losing the focus keeps the changes on this computer and uploads nothing")]
    public async Task AutoSaveOff()
    {
        _drive.File("f1", "notes.md", "rev1", "# Notes\n").Uploaded("f1", "notes.md", "rev2");
        var (appSession, window) = await OpenedAsync();
        appSession.Settings.AutoSave = false;
        window.ActiveDocument.Editor.Markdown = "# Notes\n\nMore.\n";

        window.ActiveDocument.FlushAutoSave();
        await Task.Delay(50, TestContext.Current.CancellationToken);

        Assert.Empty(_drive.Uploads("f1"));
        Assert.True(window.ActiveDocument.Document.IsDirty);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "When the file changed on Drive since it was read, the changes go to a backup, Drive's version is read, and the user is told where the backup is")]
    public async Task Conflict()
    {
        _drive.Metadata("f1", "notes.md", "rev1").Metadata("f1", "notes.md", "rev1").Metadata("f1", "notes.md", "rev2")
            .Content("f1", "# Notes\n").Content("f1", "# Changed\n")
            .Uploaded("f1", "notes.md", "rev3");
        var (appSession, window) = await OpenedAsync();
        window.ActiveDocument.Editor.Markdown = "# Notes\n\nMore.\n";

        var saving = window.ActiveDocument.SaveAsync();
        var dialog = await Dialogs.NextAsync(window);
        Assert.Contains(Dialogs.All<Avalonia.Controls.TextBlock>(dialog), t => t.Text == Loc.F(nameof(Strings.Drive_ConflictMessage), "notes.md"));
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_OK)));

        Assert.False(await saving);
        Assert.Empty(_drive.Uploads("f1"));
        Assert.Equal("# Changed\n", window.ActiveDocument.Document.Text);
        Assert.False(window.ActiveDocument.Document.IsDirty);
        Assert.Equal("# Notes\n\nMore.\n", File.ReadAllText(Assert.Single(Directory.GetFiles(appSession.DriveDrafts.BackupsFolder))));
        Assert.Null(appSession.DriveDrafts.Load("f1"));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A connection that stopped working keeps the changes in the draft, points to the Connections page, and opens no browser")]
    public async Task ReconnectNeeded()
    {
        _drive.Metadata("f1", "notes.md", "rev1").Metadata("f1", "notes.md", "rev1")
            .On("GET files/f1", HttpStatusCode.Unauthorized, """{"error":{"code":401,"message":"Invalid Credentials"}}""")
            .Content("f1", "# Notes\n");
        _signIn.Refresh = _ => throw new DriveException(DriveFailure.ReconnectNeeded, "invalid_grant");
        var (appSession, window) = await OpenedAsync();
        window.ActiveDocument.Editor.Markdown = "# Notes\n\nMore.\n";

        var saving = window.ActiveDocument.SaveAsync();
        var dialog = await Dialogs.NextAsync(window);
        Assert.Contains(Dialogs.All<Avalonia.Controls.Button>(dialog), b => b.Content as string == Loc.T(nameof(Strings.Action_OpenSettings)));
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_Cancel)));

        Assert.False(await saving);
        Assert.Equal(Loc.T(nameof(Strings.Drive_StatusReconnect)), window.ActiveDocument.Error);
        Assert.Equal("# Notes\n\nMore.\n", appSession.DriveDrafts.Load("f1")!.Value.Text);
        Assert.Equal(DriveConnection.ReconnectNeeded, await appSession.DriveSession.ConnectionAsync());
        Assert.Empty(_drive.Uploads("f1"));
        Assert.Equal(0, _signIn.BrowserOpened);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A file that cannot be read while offline shows its draft, with the changes to upload later")]
    public async Task OfflineDraft()
    {
        _drive.On("GET files/f1", HttpStatusCode.ServiceUnavailable, Unavailable);
        var appSession = NewAppSession(_store);
        appSession.DriveDrafts.Save(new DriveFileContent(new DriveFile("f1", "notes.md", "rev1"), new DocumentText("# Notes\n", false)), "# Notes\n\nMore.\n");
        var window = appSession.NewWindow();

        Assert.Null(await window.OpenDriveFileAsync("f1"));

        Assert.Equal("# Notes\n\nMore.\n", window.ActiveDocument.Document.Text);
        Assert.True(window.ActiveDocument.Document.IsDirty);
        Assert.Equal(Loc.F(nameof(Strings.Drive_StatusOffline), "Backend Error"), window.ActiveDocument.Error);
        Assert.Empty(window.OwnedWindows);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Changes kept for a file Drive no longer has go to a backup the user is shown")]
    public async Task GoneDraft()
    {
        var appSession = NewAppSession(_store);
        appSession.DriveDrafts.Save(new DriveFileContent(new DriveFile("f1", "notes.md", "rev1"), new DocumentText("# Notes\n", false)), "# Notes\n\nMore.\n");
        var window = appSession.NewWindow();

        var opening = window.OpenDriveFileAsync("f1");
        var dialog = await Dialogs.NextAsync(window);
        Assert.Contains(Dialogs.All<Avalonia.Controls.TextBlock>(dialog), t => t.Text == Loc.F(nameof(Strings.Drive_GoneMessage), "notes.md"));
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_OK)));

        Assert.Equal(DriveFailure.NotFound, await opening);
        Assert.Equal("# Notes\n\nMore.\n", File.ReadAllText(Assert.Single(Directory.GetFiles(appSession.DriveDrafts.BackupsFolder))));
        Assert.Null(appSession.DriveDrafts.Load("f1"));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Leaving a file whose changes could be neither uploaded nor kept asks first")]
    public async Task LeavingAsks()
    {
        _drive.File("f1", "notes.md", "rev1", "# Notes\n");
        var (_, window) = await OpenedAsync();
        // A file where the drafts folder should be keeps any draft from being written.
        await File.WriteAllTextAsync(Path.Combine(_temp.Path, "Google Drive Drafts"), "x", TestContext.Current.CancellationToken);
        _drive.On("GET files/f1", HttpStatusCode.ServiceUnavailable, Unavailable);
        window.ActiveDocument.Editor.Markdown = "# Notes\n\nMore.\n";

        var leaving = window.ActiveDocument.LeaveAsync();
        var dialog = await Dialogs.NextAsync(window);
        Assert.Contains(Dialogs.All<Avalonia.Controls.TextBlock>(dialog), t => t.Text == Loc.F(nameof(Strings.Drive_NotKeptMessage), "notes.md"));
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_Cancel)));

        Assert.False(await leaving);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Changes kept as a draft come back when the file on Drive is still the one they were made to")]
    public async Task RestoresDraft()
    {
        _drive.File("f1", "notes.md", "rev1", "# Notes\n");
        var appSession = NewAppSession(_store);
        appSession.DriveDrafts.Save(new DriveFileContent(new DriveFile("f1", "notes.md", "rev1"), new DocumentText("# Notes\n", false)), "# Notes\n\nMore.\n");
        var window = appSession.NewWindow();

        await window.OpenDriveFileAsync("f1");

        Assert.Equal("# Notes\n\nMore.\n", window.ActiveDocument.Document.Text);
        Assert.True(window.ActiveDocument.Document.IsDirty);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A draft of a file that changed on Drive since goes to a backup, and the file opens as Drive has it")]
    public async Task DraftConflict()
    {
        _drive.File("f1", "notes.md", "rev2", "# Changed\n");
        var appSession = NewAppSession(_store);
        appSession.DriveDrafts.Save(new DriveFileContent(new DriveFile("f1", "notes.md", "rev1"), new DocumentText("# Notes\n", false)), "# Notes\n\nMore.\n");
        var window = appSession.NewWindow();

        var opening = window.OpenDriveFileAsync("f1");
        var dialog = await Dialogs.NextAsync(window);
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_OK)));
        await opening;

        Assert.Equal("# Changed\n", window.ActiveDocument.Document.Text);
        Assert.False(window.ActiveDocument.Document.IsDirty);
        Assert.Equal("# Notes\n\nMore.\n", File.ReadAllText(Assert.Single(Directory.GetFiles(appSession.DriveDrafts.BackupsFolder))));
        Assert.Null(appSession.DriveDrafts.Load("f1"));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Coming back to a file that changed on Drive and not here shows Drive's version")]
    public async Task Reloads()
    {
        _drive.Metadata("f1", "notes.md", "rev1").Metadata("f1", "notes.md", "rev1").Metadata("f1", "notes.md", "rev2")
            .Content("f1", "# Notes\n").Content("f1", "# Changed\n");
        var (_, window) = await OpenedAsync();

        await window.ActiveDocument.CheckDriveFileAsync();

        Assert.Equal("# Changed\n", window.ActiveDocument.Document.Text);
        Assert.Equal("rev2", window.ActiveDocument.Document.Drive!.File.Revision);
        Assert.False(window.ActiveDocument.Document.IsDirty);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Open Recent opens a Drive file again without the browser, and forgets one Drive no longer has")]
    public async Task OpensRecent()
    {
        _drive.File("f1", "notes.md", "rev1", "# Notes\n");
        var appSession = NewAppSession(_store);
        var found = new RecentDocument { DriveFileId = "f1", DriveFileName = "notes.md" };
        var gone = new RecentDocument { DriveFileId = "gone", DriveFileName = "old.md" };
        appSession.Settings.RecentDocuments.AddRange([found, gone]);
        var window = appSession.NewWindow();

        await appSession.OpenRecentAsync(found, window);
        Assert.Equal("# Notes\n", window.ActiveDocument.Document.Text);

        var opening = appSession.OpenRecentAsync(gone, window);
        var dialog = await Dialogs.NextAsync(window);
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_OK)));
        await opening;

        Assert.DoesNotContain(appSession.Settings.RecentDocuments, r => r.DriveFileId == "gone");
        Assert.Equal(0, _signIn.BrowserOpened);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "An image pasted into a Drive file is not added yet, and the user is told so")]
    public async Task ImagesNotYet()
    {
        _drive.File("f1", "notes.md", "rev1", "# Notes\n");
        var (_, window) = await OpenedAsync();

        var adding = window.ActiveDocument.AddImagesAsync([(null, s_png)]);
        var dialog = await Dialogs.NextAsync(window);
        Assert.Contains(Dialogs.All<Avalonia.Controls.TextBlock>(dialog), t => t.Text == Loc.T(nameof(Strings.Drive_ImagesNotYet)));
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_OK)));
        await adding;

        Assert.Equal("# Notes\n", window.ActiveDocument.Document.Text);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The first use of AI on a Drive document says once where its content goes")]
    public async Task AiNoticeOnce()
    {
        var appSession = NewAppSession(_store);
        var window = appSession.NewWindow();

        appSession.NoteAiOnDriveDocument(window);
        var dialog = await Dialogs.NextAsync(window);
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_OK)));
        appSession.NoteAiOnDriveDocument(window);
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.True(appSession.Settings.DriveAiNoticeShown);
        Assert.DoesNotContain(window.OwnedWindows, w => w.IsVisible);
        window.Close();
    }

    private async Task<(AppSession AppSession, DocumentWindow Window)> OpenedAsync()
    {
        var appSession = NewAppSession(_store);
        var window = appSession.NewWindow();
        Assert.Null(await window.OpenDriveFileAsync("f1"));
        return (appSession, window);
    }

    private AppSession NewAppSession(InMemoryCredentialStore store)
    {
        var credentials = Task.FromResult<ICredentialStore>(store);
        var appSession = new AppSession(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), credentials)
        {
            Http = new HttpClient(_drive, disposeHandler: false),
        };
        appSession.Settings.Mode = DocumentMode.Edit;
        appSession.DriveSession = new DriveSession(credentials, _signIn, TimeProvider.System);
        return appSession;
    }
}
