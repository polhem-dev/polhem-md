using PolhemMd.Folders;
using PolhemMd.GitHub;

namespace PolhemMd.UnitTests.GitHub;

public sealed class GitHubTreeTests
{
    [Fact(DisplayName = "A repository's files make a tree of folders first, each group by name, with paths as full paths")]
    public void BuildsTree()
    {
        var tree = GitHubTree.Build(["README.md", "docs/guide/b.md", "docs/a.md", "Zeta.md", "api/x.md"]);

        Assert.Equal(["api", "docs", "README.md", "Zeta.md"], tree.Select(e => e.Name));
        var docs = tree[1];
        Assert.True(docs.IsDirectory);
        Assert.Equal("docs", docs.FullPath);
        Assert.Equal(["guide", "a.md"], docs.Children.Select(e => e.Name));
        Assert.Equal("docs/guide/b.md", docs.Children[0].Children.Single().FullPath);
    }

    [Fact(DisplayName = "Hidden entries and dependency folders are left out of a repository's tree")]
    public void SkipsHidden()
    {
        var tree = GitHubTree.Build([".github/PULL_REQUEST_TEMPLATE.md", "node_modules/x/README.md", "a/.notes.md", "a/b.md"]);

        var only = Assert.Single(tree);
        Assert.Equal(["b.md"], only.Children.Select(e => e.Name));
    }

    [Fact(DisplayName = "A very large repository's tree stops at the most entries the sidebar lists")]
    public void StopsAtBudget()
    {
        var tree = GitHubTree.Build(Enumerable.Range(0, FolderScanner.MaxEntries + 10).Select(i => $"f{i:D5}.md"));

        Assert.Equal(FolderScanner.MaxEntries, tree.Count);
    }
}
