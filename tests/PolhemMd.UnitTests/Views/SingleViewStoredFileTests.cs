using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.Documents;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.UnitTests.Documents;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

/// <summary>
/// Files the system hands over without a path, as Android's Storage Access Framework does: read, saved and opened again
/// through the system rather than by path.
/// </summary>
public sealed class SingleViewStoredFileTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "A file handed over without a path opens on a page named after it, and auto save writes it back")]
    public async Task AutoSave()
    {
        var (window, main, appSession) = Show();
        var file = new MemoryStoredFile("notes.md", "# Notes\n"u8.ToArray(), "content://notes");

        var page = await OpenAsync(main, file);
        Assert.Equal("notes.md", page.Title);
        Assert.Equal("content://notes", appSession.Settings.RecentDocuments[0].StoredBookmark);

        page.SetMode(DocumentMode.Edit);
        Assert.False(page.SaveButton.IsVisible);
        page.View.Editor.Markdown = "# Notes\n\nTwo.\n";
        Assert.True(page.View.CanAutoSave);
        page.View.FlushAutoSave();
        await SettleAsync(() => !page.View.Document.IsDirty);

        Assert.Equal("# Notes\n\nTwo.\n"u8.ToArray(), file.Bytes);
        Assert.Equal(Loc.T(nameof(Strings.Document_Saved)), page.StatusText);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "With auto save off, Save writes the file back, and a failure says why")]
    public async Task SaveButton()
    {
        var (window, main, appSession) = Show();
        appSession.Settings.AutoSave = false;
        var file = new MemoryStoredFile("notes.md", "a"u8.ToArray()) { FailWrites = true };
        var page = await OpenAsync(main, file);
        page.SetMode(DocumentMode.Edit);
        page.View.Editor.Markdown = "b";

        var saving = page.View.SaveAsync();
        await SettleAsync(() => main.Overlay.IsShowing);
        Dialogs.Click(Dialogs.Button(main.Overlay, Loc.T(nameof(Strings.Action_OK))));
        Assert.False(await saving);
        Assert.True(page.View.Document.IsDirty);

        file.FailWrites = false;
        Assert.True(await page.View.SaveAsync());
        Assert.Equal("b"u8.ToArray(), file.Bytes);
        Assert.Equal(1, file.Writes);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "An auto save that fails says so in the status, and closing waits for the next one instead of asking")]
    public async Task AutoSaveFails()
    {
        var (window, main, _) = Show();
        var file = new MemoryStoredFile("notes.md", "a"u8.ToArray()) { FailWrites = true };
        var page = await OpenAsync(main, file);
        page.SetMode(DocumentMode.Edit);
        page.View.Editor.Markdown = "b";

        page.View.FlushAutoSave();
        await SettleAsync(() => page.View.Error is not null);
        Assert.True(page.View.Document.IsDirty);

        file.FailWrites = false;
        Assert.True(await page.View.ConfirmCloseAsync());
        Assert.Equal("b"u8.ToArray(), file.Bytes);
        Assert.False(main.Overlay.IsShowing);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A file that cannot be written in place is left to Save As, and auto save leaves it alone")]
    public async Task CannotWrite()
    {
        var (window, main, _) = Show();
        var file = new MemoryStoredFile("notes.md", "a"u8.ToArray()) { CanWrite = false };
        var page = await OpenAsync(main, file);
        page.SetMode(DocumentMode.Edit);
        page.View.Editor.Markdown = "b";

        Assert.False(page.View.CanAutoSave);
        Assert.True(page.SaveButton.IsVisible);
        page.View.FlushAutoSave();
        // Save asks for a new file, which the headless picker never gives, so nothing is written.
        Assert.False(await page.View.SaveAsync());
        Assert.Equal(0, file.Writes);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Save As a file handed over without a path makes it the document's file, and a failure says why")]
    public async Task SaveAs()
    {
        var (window, main, appSession) = Show();
        var path = Path.Combine(_temp.Path, "notes.md");
        File.WriteAllText(path, "# Notes\n");
        await main.OpenLocalFileAsync(path);
        await SettleAsync(() => !main.Pages.IsNavigating && main.Pages.CurrentPage is DocumentPage { View.IsBlank: false });
        var view = ((DocumentPage)main.Pages.CurrentPage!).View;

        var refused = new MemoryStoredFile("copy.md", []) { FailWrites = true };
        var saving = view.SaveAsStoredAsync(refused);
        await SettleAsync(() => main.Overlay.IsShowing);
        Dialogs.Click(Dialogs.Button(main.Overlay, Loc.T(nameof(Strings.Action_OK))));
        Assert.False(await saving);
        Assert.Equal(path, view.Document.Path);

        var copy = new MemoryStoredFile("copy.md", [], "content://copy");
        Assert.True(await view.SaveAsStoredAsync(copy));
        Assert.Same(copy, view.Document.Stored);
        Assert.Null(view.Document.Path);
        Assert.Equal("# Notes\n"u8.ToArray(), copy.Bytes);
        Assert.Equal("content://copy", appSession.Settings.RecentDocuments[0].StoredBookmark);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A file that cannot be read says why and takes its page away")]
    public async Task CannotRead()
    {
        var (window, main, _) = Show();
        var file = new MemoryStoredFile("notes.md", []) { FailReads = true };

        var opening = main.OpenStoredFileAsync(file);
        await SettleAsync(() => main.Overlay.IsShowing);
        Dialogs.Click(Dialogs.Button(main.Overlay, Loc.T(nameof(Strings.Action_OK))));

        Assert.False(await opening);
        await SettleAsync(() => !main.Pages.IsNavigating);
        Assert.Same(main.Home, main.Pages.CurrentPage);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A picked file is read and written through the storage item, and opens again by its bookmark")]
    public async Task StorageItem()
    {
        var (window, _, _) = Show();
        var path = Path.Combine(_temp.Path, "notes.md");
        File.WriteAllText(path, "A longer text than what is written next.");
        var picked = await window.StorageProvider.TryGetFileFromPathAsync(new Uri(path));

        var file = await StorageItemFile.CreateAsync(picked!);
        Assert.Equal("notes.md", file.Name);
        Assert.True(file.CanWrite);
        Assert.Equal("A longer text than what is written next."u8.ToArray(), await file.ReadAsync(TestContext.Current.CancellationToken));

        await file.WriteAsync("Short."u8.ToArray(), TestContext.Current.CancellationToken);
        Assert.Equal("Short.", File.ReadAllText(path));

        var again = await StorageItemFile.OpenAsync(window.StorageProvider, file.Bookmark!);
        Assert.Equal("Short."u8.ToArray(), await again!.ReadAsync(TestContext.Current.CancellationToken));

        File.Delete(path);
        await Assert.ThrowsAnyAsync<IOException>(() => again.ReadAsync(TestContext.Current.CancellationToken));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The recent list opens a file by its bookmark, and one that cannot be read leaves the list")]
    public async Task Recent()
    {
        var path = Path.Combine(_temp.Path, "notes.md");
        File.WriteAllText(path, "# Notes\n");
        var (window, main, appSession) = Show();
        var picked = await window.StorageProvider.TryGetFileFromPathAsync(new Uri(path));
        var bookmark = (await StorageItemFile.CreateAsync(picked!)).Bookmark!;
        var recent = new RecentDocument { StoredBookmark = bookmark, StoredName = "notes.md" };
        appSession.Settings.RecentDocuments.Add(recent);

        await main.OpenRecentDocumentAsync(recent, "notes.md");
        await SettleAsync(() => main.Pages.CurrentPage is DocumentPage { View.IsBlank: false });
        Assert.Equal("# Notes\n", ((DocumentPage)main.Pages.CurrentPage!).View.Document.Text);

        File.Delete(path);
        var opening = main.OpenRecentDocumentAsync(appSession.Settings.RecentDocuments[0], "notes.md");
        await SettleAsync(() => main.Overlay.IsShowing);
        Dialogs.Click(Dialogs.Button(main.Overlay, Loc.T(nameof(Strings.Action_OK))));
        await opening;
        Assert.Empty(appSession.Settings.RecentDocuments);
        window.Close();
    }

    private static async Task<DocumentPage> OpenAsync(MainView main, IStoredFile file)
    {
        Assert.True(await main.OpenStoredFileAsync(file));
        await SettleAsync(() => !main.Pages.IsNavigating && main.Pages.CurrentPage is DocumentPage { View.IsBlank: false });
        return (DocumentPage)main.Pages.CurrentPage!;
    }

    private static async Task SettleAsync(Func<bool> done)
    {
        for (var i = 0; i < 400 && !done(); i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
        Assert.True(done());
    }

    private (Window Window, MainView Main, AppSession AppSession) Show()
    {
        var appSession = new AppSession(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()))
        {
            // No test reaches the web.
            Http = new FakeHttpHandler().Client(),
        };
        var main = new MainView(appSession);
        var window = new Window { Width = 390, Height = 844, Content = main };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, main, appSession);
    }
}
