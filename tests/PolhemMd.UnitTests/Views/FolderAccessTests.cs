using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.Folders;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

/// <summary>
/// The folder beside a document that the App Sandbox keeps from the app until the user allows it. The tests stand in for
/// the sandbox with a folder whose files can be opened by name but not listed, as a sandboxed app finds such a folder.
/// </summary>
public sealed class FolderAccessTests : IDisposable
{
    private const string Text = "# Notes\n\n![chart](chart.png)\n\n[More](more.md)\n";

    private readonly TempDirectory _temp = new();
    private string? _locked;

    public void Dispose()
    {
        Unlock();
        _temp.Dispose();
    }

    [AvaloniaFact(DisplayName = "Outside a sandbox the images beside a document load at once, without the access bar")]
    public async Task NoSandbox()
    {
        var (appSession, window, document) = await OpenAsync(sandboxed: false);

        Assert.Empty(window.Workbench.ActiveDocument.Viewer.HeldBackImages);
        Assert.False(window.Workbench.ActiveDocument.ShowsAccessBar);
        Assert.True(window.Workbench.ActiveDocument.TryOpenLink(new Uri(Path.Combine(Path.GetDirectoryName(document)!, "more.md")), out var opening));
        await opening;
        // A linked document opens in the tab shown.
        Assert.Single(appSession.Windows);
        Assert.Single(window.Workbench.Tabs);
        Assert.Equal("more.md", Path.GetFileName(window.Workbench.ActiveDocument.DocumentPath));
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "In a sandbox the images of a folder not allowed wait for the bar, and show once the folder is allowed")]
    public async Task ImagesWaitForFolder()
    {
        var (appSession, window, document) = await OpenAsync(sandboxed: true);
        var folder = Path.GetDirectoryName(document)!;

        Assert.Equal([new Uri(Path.Combine(folder, "chart.png"))], window.Workbench.ActiveDocument.Viewer.HeldBackImages);
        Assert.True(window.Workbench.ActiveDocument.ShowsAccessBar);
        Assert.False(window.Workbench.ActiveDocument.ShowsImagesBar);

        string? asked = null;
        window.Workbench.ActiveDocument.ChooseFolderToAllow = start =>
        {
            asked = start;
            Unlock();
            return Task.FromResult<string?>(start);
        };
        await window.Workbench.ActiveDocument.AllowHeldBackFolderAsync();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(folder, asked);
        Assert.Empty(window.Workbench.ActiveDocument.Viewer.HeldBackImages);
        Assert.False(window.Workbench.ActiveDocument.ShowsAccessBar);
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "In a sandbox a link to a file in a folder not allowed asks for the folder, then opens the file")]
    public async Task LinkAsksForFolder()
    {
        var (appSession, window, document) = await OpenAsync(sandboxed: true);
        var linked = Path.Combine(Path.GetDirectoryName(document)!, "more.md");
        window.Workbench.ActiveDocument.ChooseFolderToAllow = start =>
        {
            Unlock();
            return Task.FromResult<string?>(start);
        };

        Assert.True(window.Workbench.ActiveDocument.TryOpenLink(new Uri(linked), out var opening));
        await opening;

        Assert.Contains(appSession.Windows, w => w.Workbench.ActiveDocument.DocumentPath == Path.GetFullPath(linked));
        CloseAll(appSession);
    }

    [AvaloniaFact(DisplayName = "A folder the user does not choose leaves the images waiting and the link unopened")]
    public async Task NotChosen()
    {
        var (appSession, window, document) = await OpenAsync(sandboxed: true);
        window.Workbench.ActiveDocument.ChooseFolderToAllow = _ => Task.FromResult<string?>(null);

        await window.Workbench.ActiveDocument.AllowHeldBackFolderAsync();
        Assert.True(window.Workbench.ActiveDocument.TryOpenLink(new Uri(Path.Combine(Path.GetDirectoryName(document)!, "more.md")), out var opening));
        await opening;

        Assert.True(window.Workbench.ActiveDocument.ShowsAccessBar);
        Assert.Single(appSession.Windows);
        CloseAll(appSession);
    }

    [Fact(DisplayName = "An allowed folder whose bookmark no longer finds it is let go")]
    public void LetsGoOfLostFolders()
    {
        var settings = new AppSettings();
        settings.AllowedFolders.Add(new AllowedFolder { Path = _temp.Path, Bookmark = "not a bookmark" });
        var saved = 0;
        var access = new FolderAccess(settings, FolderBookmarks.Shared, () => saved++) { IsSandboxed = true };

        Assert.True(access.CanRead(_temp.Path));

        Assert.Empty(settings.AllowedFolders);
        Assert.Equal(1, saved);
    }

    [Fact(DisplayName = "Allowed folders are kept latest first, each once, and only so many")]
    public void KeepsLatestFolders()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Only macOS has bookmarks.");
        var settings = new AppSettings();
        var access = new FolderAccess(settings, FolderBookmarks.Shared, () => { });
        var folders = Enumerable.Range(0, FolderAccess.MaxKept + 2)
            .Select(i => Path.GetDirectoryName(_temp.File(Path.Combine($"f{i}", "a.md"), "a"))!)
            .ToList();

        foreach (var folder in folders)
        {
            access.Allow(folder);
        }
        access.Allow(folders[^2]);

        Assert.Equal(FolderAccess.MaxKept, settings.AllowedFolders.Count);
        Assert.Equal(Path.GetFullPath(folders[^2]), settings.AllowedFolders[0].Path);
        Assert.Equal(Path.GetFullPath(folders[^1]), settings.AllowedFolders[1].Path);
        Assert.Single(settings.AllowedFolders, f => f.Path == Path.GetFullPath(folders[^2]));
    }

    private async Task<(AppSession AppSession, DocumentWindow Window, string Document)> OpenAsync(bool sandboxed)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The tests lock the folder with Unix permissions.");
        var document = _temp.File(Path.Combine("notes", "notes.md"), Text);
        _temp.File(Path.Combine("notes", "more.md"), "# More\n");
        _temp.File(Path.Combine("notes", "chart.png"), "not an image");
        var appSession = new AppSession(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        appSession.FolderAccess.IsSandboxed = sandboxed;
        if (sandboxed)
        {
            Lock(Path.GetDirectoryName(document)!);
        }
        var window = appSession.NewWindow();
        window.Show();
        // No image is read in tests; what matters is which are asked for.
        window.Workbench.ActiveDocument.Viewer.ImageLoader = (_, _) => Task.FromResult<Stream?>(null);
        await window.Workbench.ActiveDocument.LoadFileAsync(document);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        return (appSession, window, Path.GetFullPath(document));
    }

    /// <summary>Lets the folder's files be opened by name but not listed, as the sandbox lets a folder not allowed.</summary>
    private void Lock(string folder)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(folder, UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            _locked = folder;
        }
    }

    private void Unlock()
    {
        if (_locked is { } folder && !OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            _locked = null;
        }
    }

    private static void CloseAll(AppSession appSession)
    {
        foreach (var open in appSession.Windows.ToList())
        {
            open.Close();
        }
    }
}
