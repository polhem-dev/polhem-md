using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.Settings;

namespace PolhemMd.UnitTests;

public sealed class WorkspaceFolderTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "A new window shows the last folder once it is up, not before")]
    public void LastFolderAfterOpening()
    {
        _temp.File(Path.Combine("notes", "a.md"), "a");
        var workspace = NewWorkspace();
        workspace.Settings.LastFolder = Path.Combine(_temp.Path, "notes");

        var window = workspace.NewWindow();
        Assert.Null(window.Sidebar.Folder);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(Path.GetFullPath(Path.Combine(_temp.Path, "notes")), window.Sidebar.Folder);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A folder opened before the last one is restored stays shown")]
    public void OpenedFolderStays()
    {
        _temp.File(Path.Combine("notes", "a.md"), "a");
        _temp.File(Path.Combine("other", "b.md"), "b");
        var workspace = NewWorkspace();
        workspace.Settings.LastFolder = Path.Combine(_temp.Path, "notes");

        var window = workspace.NewWindow();
        window.ShowFolder(Path.Combine(_temp.Path, "other"));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(Path.GetFullPath(Path.Combine(_temp.Path, "other")), window.Sidebar.Folder);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A folder renamed since it was opened is found again through its bookmark")]
    public void RenamedFolderFound()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Only macOS has bookmarks.");
        _temp.File(Path.Combine("notes", "a.md"), "a");
        var first = NewWorkspace();
        first.RememberFolder(Path.Combine(_temp.Path, "notes"));
        first.SaveSettings();
        Directory.Move(Path.Combine(_temp.Path, "notes"), Path.Combine(_temp.Path, "renamed"));

        var workspace = NewWorkspace();
        var window = workspace.NewWindow();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("renamed", Path.GetFileName(window.Sidebar.Folder));
        Assert.True(File.Exists(Path.Combine(window.Sidebar.Folder!, "a.md")));
        Assert.Equal(window.Sidebar.Folder, NewWorkspace().Settings.LastFolder);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A last folder kept without a bookmark is given one when it is shown")]
    public void OldSettingsGetBookmark()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Only macOS has bookmarks.");
        _temp.File(Path.Combine("notes", "a.md"), "a");
        var workspace = NewWorkspace();
        workspace.Settings.LastFolder = Path.Combine(_temp.Path, "notes");

        var window = workspace.NewWindow();
        Dispatcher.UIThread.RunJobs();

        Assert.NotNull(NewWorkspace().Settings.LastFolderBookmark);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A bookmark that no longer finds its folder leaves the folder at its path")]
    public void BrokenBookmarkFallsBack()
    {
        _temp.File(Path.Combine("notes", "a.md"), "a");
        var workspace = NewWorkspace();
        workspace.Settings.LastFolder = Path.Combine(_temp.Path, "notes");
        workspace.Settings.LastFolderBookmark = "not a bookmark";

        var window = workspace.NewWindow();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(Path.GetFullPath(Path.Combine(_temp.Path, "notes")), window.Sidebar.Folder);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A folder opened in this run is the one a new window shows")]
    public void RememberedFolderShown()
    {
        _temp.File(Path.Combine("notes", "a.md"), "a");
        var workspace = NewWorkspace();
        workspace.RememberFolder(Path.Combine(_temp.Path, "notes"));

        var window = workspace.NewWindow();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(Path.GetFullPath(Path.Combine(_temp.Path, "notes")), window.Sidebar.Folder);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A last folder that is gone is not shown")]
    public void MissingFolderNotShown()
    {
        var workspace = NewWorkspace();
        workspace.Settings.LastFolder = Path.Combine(_temp.Path, "gone");

        var window = workspace.NewWindow();
        Dispatcher.UIThread.RunJobs();

        Assert.Null(window.Sidebar.Folder);
        window.Close();
    }

    private Workspace NewWorkspace() =>
        new(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
}
