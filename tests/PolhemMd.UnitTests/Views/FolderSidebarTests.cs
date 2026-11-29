using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class FolderSidebarTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "New File creates an empty Markdown file in the folder and opens it")]
    public void CreatesFile()
    {
        _temp.File("a.md", "a");
        var sidebar = new FolderSidebar();
        string? opened = null;
        sidebar.FileActivated += (_, path) => opened = path;
        sidebar.ShowFolder(_temp.Path);

        sidebar.StartNewFile("ideas");
        Assert.Null(sidebar.ConfirmNewFile());

        var expected = Path.Combine(Path.GetFullPath(_temp.Path), "ideas.md");
        Assert.Equal(expected, opened);
        Assert.Equal(string.Empty, File.ReadAllText(expected));
        sidebar.Dispose();
    }

    [AvaloniaFact(DisplayName = "New File says why a name cannot be used, and creates nothing")]
    public void RefusesName()
    {
        _temp.File("a.md", "a");
        var sidebar = new FolderSidebar();
        var opened = false;
        sidebar.FileActivated += (_, _) => opened = true;
        sidebar.ShowFolder(_temp.Path);

        sidebar.StartNewFile("a");
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("already exists", sidebar.ConfirmNewFile(), StringComparison.Ordinal);
        Assert.False(opened);
        Assert.Equal("a", File.ReadAllText(Path.Combine(_temp.Path, "a.md")));
        sidebar.Dispose();
    }
}
