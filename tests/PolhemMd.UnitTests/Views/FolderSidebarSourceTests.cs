using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PolhemMd.Folders;
using PolhemMd.GitHub;
using PolhemMd.GoogleDrive;
using PolhemMd.Localization;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

/// <summary>
/// The explorer's list for each kind of workspace: which event picking a file raises, which Refresh asks for, and New
/// File in a Google Drive folder.
/// </summary>
public sealed class FolderSidebarSourceTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private static DriveListing DriveNotes(params string[] names) => new(
        new DriveFolder("d1", "Notes"),
        [.. names.Select((name, i) => new FolderEntry(name, $"f{i + 1}", IsDirectory: false, []))],
        new HashSet<string>(StringComparer.Ordinal) { "d1" },
        names.Select((name, i) => new DriveFile($"f{i + 1}", name, "1")).ToDictionary(f => f.Id, StringComparer.Ordinal));

    private static (Window Window, FolderSidebar Sidebar) Shown()
    {
        var sidebar = new FolderSidebar();
        var window = new Window { Content = sidebar, Width = 300, Height = 400 };
        window.Show();
        return (window, sidebar);
    }

    private static void Layout(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    private static TreeView Tree(FolderSidebar sidebar) => sidebar.GetVisualDescendants().OfType<TreeView>().Single();

    private static Point RowPoint(Window window, FolderSidebar sidebar, string name)
    {
        var row = sidebar.GetVisualDescendants().OfType<TreeViewItem>().Single(r => r.DataContext is FolderEntry entry && entry.Name == name);
        return row.TranslatePoint(new Point(40, 12), window)!.Value;
    }

    private static RawInputModifiers CommandKey() =>
        Shortcuts.CommandModifier() == KeyModifiers.Meta ? RawInputModifiers.Meta : RawInputModifiers.Control;

    private static void ClickRefresh(FolderSidebar sidebar) =>
        Dialogs.Click(sidebar.GetLogicalDescendants().OfType<Button>().Single(b => ToolTip.GetTip(b) as string == Loc.T(nameof(Strings.Sidebar_Refresh))));

    [AvaloniaFact(DisplayName = "A click on a file of a folder opens it in the preview tab, and a click with the command key in a tab of its own")]
    public void FolderClicks()
    {
        _temp.File("a.md", "a");
        _temp.File("b.md", "b");
        var (window, sidebar) = Shown();
        var opened = new List<string>();
        sidebar.FileActivated += (_, path) => opened.Add("preview " + Path.GetFileName(path));
        sidebar.FileActivatedInNewTab += (_, path) => opened.Add("tab " + Path.GetFileName(path));
        sidebar.ShowFolder(_temp.Path);
        Layout(window);

        var a = RowPoint(window, sidebar, "a.md");
        window.MouseDown(a, MouseButton.Left);
        window.MouseUp(a, MouseButton.Left);
        var b = RowPoint(window, sidebar, "b.md");
        window.MouseDown(b, MouseButton.Left, CommandKey());
        window.MouseUp(b, MouseButton.Left, CommandKey());

        Assert.Equal(["preview a.md", "tab b.md"], opened);
        window.Close();
        sidebar.Dispose();
    }

    [AvaloniaFact(DisplayName = "A right click on a file selects it for its menu without opening it")]
    public void RightClickDoesNotOpen()
    {
        _temp.File("a.md", "a");
        var (window, sidebar) = Shown();
        var opened = false;
        sidebar.FileActivated += (_, _) => opened = true;
        sidebar.FileActivatedInNewTab += (_, _) => opened = true;
        sidebar.ShowFolder(_temp.Path);
        Layout(window);

        var a = RowPoint(window, sidebar, "a.md");
        window.MouseDown(a, MouseButton.Right);
        window.MouseUp(a, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();

        Assert.False(opened);
        window.Close();
        sidebar.Dispose();
    }

    [AvaloniaFact(DisplayName = "Picking a file of a Google Drive folder asks for it by its Drive ID, in the preview tab or a tab of its own")]
    public void DriveFiles()
    {
        var (window, sidebar) = Shown();
        var opened = new List<string>();
        sidebar.DriveFileActivated += (_, id) => opened.Add("preview " + id);
        sidebar.DriveFileActivatedInNewTab += (_, id) => opened.Add("tab " + id);
        sidebar.FileActivated += (_, path) => opened.Add("file " + path);
        sidebar.ShowDrive(DriveNotes("alpha.md", "beta.md"));
        Layout(window);

        Tree(sidebar).SelectedItem = sidebar.Entries![0];
        var beta = RowPoint(window, sidebar, "beta.md");
        window.MouseDown(beta, MouseButton.Left, CommandKey());
        window.MouseUp(beta, MouseButton.Left, CommandKey());

        Assert.Equal(["preview f1", "tab f2"], opened);
        window.Close();
        sidebar.Dispose();
    }

    [AvaloniaFact(DisplayName = "Picking a file of a GitHub repository asks for its path in the repository, in the preview tab or a tab of its own")]
    public void RepositoryFiles()
    {
        var (window, sidebar) = Shown();
        var opened = new List<string>();
        sidebar.RepositoryFileActivated += (_, path) => opened.Add("preview " + path);
        sidebar.RepositoryFileActivatedInNewTab += (_, path) => opened.Add("tab " + path);
        IReadOnlyList<FolderEntry> entries = [new("README.md", "README.md", false, []), new("guide.md", "docs/guide.md", false, [])];
        sidebar.ShowRepository(new GitHubRepository("octo", "notes", CanPush: true), "main", ["main"], entries, truncated: false);
        Layout(window);

        Tree(sidebar).SelectedItem = entries[0];
        var guide = RowPoint(window, sidebar, "guide.md");
        window.MouseDown(guide, MouseButton.Left, CommandKey());
        window.MouseUp(guide, MouseButton.Left, CommandKey());

        Assert.Equal(["preview README.md", "tab docs/guide.md"], opened);
        window.Close();
        sidebar.Dispose();
    }

    [AvaloniaFact(DisplayName = "Refresh asks the window to read a repository or a Drive folder again, and lists a folder on this computer itself")]
    public void RefreshBySource()
    {
        var sidebar = new FolderSidebar();
        var asked = new List<string>();
        sidebar.RepositoryRefreshRequested += (_, _) => asked.Add("repository");
        sidebar.DriveRefreshRequested += (_, _) => asked.Add("drive");

        sidebar.ShowRepository(new GitHubRepository("octo", "notes", CanPush: true), "main", ["main"], [new("README.md", "README.md", false, [])], truncated: false);
        ClickRefresh(sidebar);
        sidebar.ShowDrive(DriveNotes("alpha.md"));
        ClickRefresh(sidebar);
        _temp.File("a.md", "a");
        sidebar.ShowFolder(_temp.Path);
        _temp.File("b.md", "b");
        ClickRefresh(sidebar);

        Assert.Equal(["repository", "drive"], asked);
        Assert.Equal(["a.md", "b.md"], sidebar.Entries!.Select(e => e.Name));
        sidebar.Dispose();
    }

    [AvaloniaFact(DisplayName = "A folder on this computer that is gone shows the explorer's empty state on Refresh")]
    public void RefreshGoneFolder()
    {
        var folder = Path.Combine(_temp.Path, "notes");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "a.md"), "a");
        var sidebar = new FolderSidebar();
        var changed = 0;
        sidebar.ShowFolder(folder);
        sidebar.FolderChanged += (_, _) => changed++;

        Directory.Delete(folder, recursive: true);
        ClickRefresh(sidebar);

        Assert.Null(sidebar.Entries);
        Assert.Equal(1, changed);
        sidebar.Dispose();
    }

    [AvaloniaFact(DisplayName = "New File in a Drive folder refuses a name the folder lists or cannot be used, without asking Drive")]
    public void DriveNewFileRefusesName()
    {
        var sidebar = new FolderSidebar();
        var asked = new List<string>();
        sidebar.CreateDriveFile = name =>
        {
            asked.Add(name);
            return Task.FromResult<string?>(null);
        };
        sidebar.ShowDrive(DriveNotes("ideas.md"));

        sidebar.StartNewFile("IDEAS");
        Assert.Equal(Loc.F(nameof(Strings.NewFile_Exists), "IDEAS.md"), sidebar.ConfirmNewFile());
        sidebar.StartNewFile("  ");
        Assert.Equal(Loc.T(nameof(Strings.NewFile_Empty)), sidebar.ConfirmNewFile());

        Assert.Empty(asked);
        sidebar.Dispose();
    }

    [AvaloniaFact(DisplayName = "New File in a Drive folder keeps the box while Drive answers, and says in it why Drive could not make the file")]
    public async Task DriveNewFileFails()
    {
        var sidebar = new FolderSidebar();
        var answer = new TaskCompletionSource<string?>();
        sidebar.CreateDriveFile = _ => answer.Task;
        sidebar.ShowDrive(DriveNotes("ideas.md"));
        var box = NameBox(sidebar);

        sidebar.StartNewFile("plans");
        Assert.Null(sidebar.ConfirmNewFile());
        Assert.False(box.IsEnabled);
        // Escape while Drive is asked does not take the box away, so the answer can be said in it.
        PressEscape(box);
        Assert.True(Panel(box).IsVisible);
        // A second Enter while the first is under way asks Drive nothing more.
        sidebar.ConfirmNewFile();
        answer.SetResult("Drive is not reachable.");
        await sidebar.CreatingDriveFile;

        Assert.True(box.IsEnabled);
        Assert.True(Panel(box).IsVisible);
        Assert.Equal("Drive is not reachable.", Error(box));
        PressEscape(box);
        Assert.False(Panel(box).IsVisible);
        sidebar.Dispose();
    }

    [AvaloniaFact(DisplayName = "New File in a Drive folder closes the box once Drive made the file")]
    public async Task DriveNewFileMade()
    {
        var sidebar = new FolderSidebar();
        string? made = null;
        sidebar.CreateDriveFile = name =>
        {
            made = name;
            return Task.FromResult<string?>(null);
        };
        sidebar.ShowDrive(DriveNotes("ideas.md"));
        var box = NameBox(sidebar);

        sidebar.StartNewFile("plans");
        Assert.Null(sidebar.ConfirmNewFile());
        await sidebar.CreatingDriveFile;

        Assert.Equal("plans.md", made);
        Assert.False(Panel(box).IsVisible);
        sidebar.Dispose();
    }

    [AvaloniaFact(DisplayName = "New File does nothing in a GitHub repository, where a file is only made by a commit")]
    public void NoNewFileInRepository()
    {
        var sidebar = new FolderSidebar();
        sidebar.ShowRepository(new GitHubRepository("octo", "notes", CanPush: true), "main", ["main"], [], truncated: false);

        sidebar.StartNewFile("plans");

        Assert.False(Panel(NameBox(sidebar)).IsVisible);
        sidebar.Dispose();
    }

    private static TextBox NameBox(FolderSidebar sidebar) =>
        sidebar.GetLogicalDescendants().OfType<TextBox>().Single(t => t.PlaceholderText == Loc.T(nameof(Strings.Sidebar_NewFilePlaceholder)));

    private static Panel Panel(TextBox box) => (Panel)box.Parent!;

    private static string? Error(TextBox box) => Panel(box).Children.OfType<TextBlock>().Single().Text;

    private static void PressEscape(TextBox box) => box.RaiseEvent(new KeyEventArgs { Key = Key.Escape, RoutedEvent = InputElement.KeyDownEvent });
}
