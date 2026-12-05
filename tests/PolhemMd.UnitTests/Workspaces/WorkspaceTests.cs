using PolhemMd.Documents;
using PolhemMd.GitHub;
using PolhemMd.Workspaces;

namespace PolhemMd.UnitTests.Workspaces;

public sealed class WorkspaceTests
{
    private static readonly string s_root = Path.Combine(Path.GetTempPath(), "notes");

    [Fact(DisplayName = "A folder workspace holds the files under it at any depth, not the folder itself nor a sibling that starts with its name")]
    public void FolderHoldsFilesUnderIt()
    {
        var workspace = new FolderWorkspace(s_root);

        Assert.True(workspace.ContainsPath(Path.Combine(s_root, "a.md")));
        Assert.True(workspace.ContainsPath(Path.Combine(s_root, "docs", "guide", "b.md")));
        Assert.False(workspace.ContainsPath(s_root));
        Assert.False(workspace.ContainsPath(s_root + "2" + Path.DirectorySeparatorChar + "a.md"));
        Assert.False(workspace.ContainsPath(Path.Combine(Path.GetTempPath(), "a.md")));
        Assert.Equal("notes", workspace.Name);
        Assert.Equal("notes", workspace.Title);
    }

    [Fact(DisplayName = "A folder workspace compares paths as the file system does: without case on macOS and Windows")]
    public void FolderFollowsFileSystemCase()
    {
        var workspace = new FolderWorkspace(s_root);
        var other = Path.Combine(Path.GetTempPath(), "NOTES", "a.md");

        Assert.Equal(!OperatingSystem.IsLinux(), workspace.ContainsPath(other));
        Assert.True(workspace.IsSamePlace(new FolderWorkspace(s_root + Path.DirectorySeparatorChar)));
        Assert.False(workspace.IsSamePlace(new FolderWorkspace(Path.Combine(s_root, "docs"))));
    }

    [Fact(DisplayName = "A repository workspace holds the files of its branch, owner and name compared without case, and no file on this computer")]
    public void RepositoryHoldsItsBranch()
    {
        var workspace = new RepositoryWorkspace(new GitHubRepository("o", "r", true, "main"), "main");

        Assert.True(workspace.ContainsFile(new GitHubFile("O", "R", "main", "README.md")));
        Assert.False(workspace.ContainsFile(new GitHubFile("o", "r", "draft", "README.md")));
        Assert.True(workspace.IsRepository(new GitHubFile("o", "r", "draft", "README.md")));
        Assert.False(workspace.ContainsFile(new GitHubFile("o", "other", "main", "README.md")));
        Assert.False(workspace.Contains(MarkdownDocument.FromAddress(new Uri("https://example.com/a.md"), "# A")));
        Assert.Equal("o/r (main)", workspace.Title);
    }

    [Fact(DisplayName = "Another branch of the same repository is the same place, so opening it does not replace the workspace")]
    public void BranchIsSamePlace()
    {
        var workspace = new RepositoryWorkspace(new GitHubRepository("o", "r", true, "main"), "main");

        Assert.True(workspace.IsSamePlace(new RepositoryWorkspace(new GitHubRepository("O", "r", true), "draft")));
        Assert.False(workspace.IsSamePlace(new RepositoryWorkspace(new GitHubRepository("o", "s", true), "main")));
        Assert.False(workspace.IsSamePlace(new FolderWorkspace(s_root)));
        Assert.False(workspace.IsSamePlace(null));
    }
}
