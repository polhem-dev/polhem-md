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

    private Workspace NewWorkspace() =>
        new(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
}
