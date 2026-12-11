using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class FolderSidebarTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "With no workspace open the explorer offers a folder, a GitHub repository and a Google Drive folder")]
    public void EmptyOffersEverySource()
    {
        var sidebar = new FolderSidebar();
        var asked = new List<string>();
        sidebar.OpenFolderRequested += (_, _) => asked.Add("folder");
        sidebar.OpenRepositoryRequested += (_, _) => asked.Add("repository");
        sidebar.OpenDriveFolderRequested += (_, _) => asked.Add("drive");

        // The online sources' buttons show only the service's name; their accessible name keeps the whole action.
        var buttons = sidebar.GetLogicalDescendants().OfType<Button>().ToList();
        foreach (var text in new[] { "Open Folder…", "Open GitHub Repository…", "Open Google Drive Folder…" })
        {
            buttons.Single(b => (AutomationProperties.GetName(b) ?? b.Content as string) == text).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }

        Assert.Equal(["folder", "repository", "drive"], asked);
        Assert.Contains(sidebar.GetLogicalDescendants().OfType<TextBlock>(), t => t.Text?.Contains("Google Drive folder", StringComparison.Ordinal) == true);
        sidebar.Dispose();
    }

    [AvaloniaFact(DisplayName = "New File creates an empty Markdown file in the folder and asks for it to be opened")]
    public void CreatesFile()
    {
        _temp.File("a.md", "a");
        var sidebar = new FolderSidebar();
        string? opened = null;
        sidebar.FileCreated += (_, path) => opened = path;
        sidebar.ShowFolder(_temp.Path);

        sidebar.StartNewFile("ideas");
        Assert.Null(sidebar.ConfirmNewFile());

        var expected = Path.Combine(Path.GetFullPath(_temp.Path), "ideas.md");
        Assert.Equal(expected, opened);
        Assert.Equal(string.Empty, File.ReadAllText(expected));
        sidebar.Dispose();
    }

    [AvaloniaFact(DisplayName = "A folder's row in the list opens as it was left, and its files show when it is open")]
    public void FolderRows()
    {
        _temp.File(Path.Combine("notes", "inner.md"), "x");
        _temp.File("top.md", "y");
        var sidebar = new FolderSidebar();
        var window = new Avalonia.Controls.Window { Content = sidebar, Width = 300, Height = 400 };
        window.Show();
        sidebar.ShowFolder(_temp.Path);
        sidebar.Highlight(Path.Combine(Path.GetFullPath(_temp.Path), "notes", "inner.md"));
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        var rows = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(sidebar).OfType<Avalonia.Controls.TreeViewItem>().ToList();
        var folder = rows.Single(r => r.DataContext is PolhemMd.Folders.FolderEntry { IsDirectory: true });
        Assert.True(folder.IsExpanded);
        Assert.Contains(rows, r => r.DataContext is PolhemMd.Folders.FolderEntry { Name: "inner.md" });

        sidebar.Refresh();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        folder = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(sidebar).OfType<Avalonia.Controls.TreeViewItem>()
            .Single(r => r.DataContext is PolhemMd.Folders.FolderEntry { IsDirectory: true });
        Assert.True(folder.IsExpanded);
        window.Close();
        sidebar.Dispose();
    }

    [AvaloniaFact(DisplayName = "A long name ends in an ellipsis clear of the scroll bar, and the list does not scroll sideways")]
    public void LongNamesClearScrollBar()
    {
        for (var i = 0; i < 40; i++)
        {
            _temp.File($"blog-a-rather-long-file-name-that-does-not-fit-{i:00}.md", "x");
        }
        var sidebar = new FolderSidebar();
        var window = new Avalonia.Controls.Window { Content = sidebar, Width = 240, Height = 300 };
        window.Show();
        sidebar.ShowFolder(_temp.Path);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        var scroll = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(sidebar).OfType<Avalonia.Controls.ScrollViewer>().First();
        var bar = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(scroll).OfType<Avalonia.Controls.Primitives.ScrollBar>()
            .Single(b => b.Orientation == Avalonia.Layout.Orientation.Vertical);
        var name = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(sidebar).OfType<Avalonia.Controls.TextBlock>()
            .First(t => t.Text?.StartsWith("blog-a-rather", StringComparison.Ordinal) == true);
        var nameRight = name.TranslatePoint(new Avalonia.Point(name.Bounds.Width, 0), scroll)!.Value.X;
        var barLeft = bar.TranslatePoint(new Avalonia.Point(0, 0), scroll)!.Value.X;

        Assert.True(scroll.Extent.Height > scroll.Viewport.Height);
        Assert.Equal(scroll.Viewport.Width, scroll.Extent.Width);
        Assert.True(nameRight <= barLeft, $"The name ends at {nameRight}, past the scroll bar at {barLeft}.");
        window.Close();
        sidebar.Dispose();
    }

    [AvaloniaFact(DisplayName = "New File says why a name cannot be used, and creates nothing")]
    public void RefusesName()
    {
        _temp.File("a.md", "a");
        var sidebar = new FolderSidebar();
        var opened = false;
        sidebar.FileCreated += (_, _) => opened = true;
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
