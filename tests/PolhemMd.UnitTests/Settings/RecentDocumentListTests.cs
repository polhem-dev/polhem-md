using PolhemMd.GitHub;
using PolhemMd.Settings;

namespace PolhemMd.UnitTests.Settings;

public sealed class RecentDocumentListTests
{
    [Fact(DisplayName = "A document opened is put first, ahead of those opened before it")]
    public void LatestFirst()
    {
        var list = new List<RecentDocument>();

        RecentDocumentList.Add(list, File("/notes/a.md"));
        RecentDocumentList.Add(list, File("/notes/b.md"));
        RecentDocumentList.Add(list, Web("https://example.test/c.md"));

        Assert.Equal(["https://example.test/c.md", "/notes/b.md", "/notes/a.md"], list.Select(RecentDocumentList.FullName));
    }

    [Fact(DisplayName = "A document opened again moves to the top rather than being listed twice")]
    public void OpenedAgainMoves()
    {
        var list = new List<RecentDocument>();
        RecentDocumentList.Add(list, File("/notes/a.md"));
        RecentDocumentList.Add(list, GitHub("octo", "notes", "main", "docs/b.md"));
        RecentDocumentList.Add(list, Web("https://example.test/c.md"));

        RecentDocumentList.Add(list, File("/notes/a.md"));
        RecentDocumentList.Add(list, GitHub("Octo", "Notes", "main", "docs/b.md"));
        RecentDocumentList.Add(list, Web("https://example.test/c.md"));

        Assert.Equal(3, list.Count);
        Assert.Equal("https://example.test/c.md", RecentDocumentList.FullName(list[0]));
        Assert.Equal("Octo", list[1].GitHubOwner);
        Assert.Equal("/notes/a.md", list[2].Path);
    }

    [Fact(DisplayName = "GitHub files on other branches or at paths differing in case are different documents")]
    public void GitHubIdentity()
    {
        var file = GitHub("octo", "notes", "main", "docs/b.md");

        Assert.True(file.IsSamePlace(GitHub("OCTO", "Notes", "main", "docs/b.md")));
        Assert.False(file.IsSamePlace(GitHub("octo", "notes", "next", "docs/b.md")));
        Assert.False(file.IsSamePlace(GitHub("octo", "notes", "main", "docs/B.md")));
        Assert.False(file.IsSamePlace(File("docs/b.md")));
    }

    [Fact(DisplayName = "The list keeps the ten documents opened last")]
    public void KeepsTen()
    {
        var list = new List<RecentDocument>();

        for (var i = 0; i < 12; i++)
        {
            RecentDocumentList.Add(list, File($"/notes/{i}.md"));
        }

        Assert.Equal(RecentDocumentList.MaxKept, list.Count);
        Assert.Equal("/notes/11.md", list[0].Path);
        Assert.Equal("/notes/2.md", list[^1].Path);
    }

    [Fact(DisplayName = "A document is named by its file name, a GitHub file with its repository, and a web document by its address")]
    public void Labels()
    {
        var onDefault = GitHub("octo", "notes", "main", "docs/guide.md");
        onDefault.OnDefaultBranch = true;
        List<RecentDocument> list =
        [
            File(Path.Combine(Path.GetTempPath(), "notes", "a.md")),
            onDefault,
            GitHub("octo", "notes", "next", "docs/b.md"),
            Web("https://example.test/c.md"),
        ];

        Assert.Equal(
            ["a.md", "guide.md — octo/notes", "b.md — octo/notes (next)", "c.md — example.test"],
            RecentDocumentList.Labels(list));
    }

    [Fact(DisplayName = "Two documents that would read the same add as much of their folders as tells them apart")]
    public void LabelsTellApart()
    {
        var sep = Path.DirectorySeparatorChar;
        var root = Path.GetTempPath();
        List<RecentDocument> list =
        [
            File(Path.Combine(root, "work", "docs", "README.md")),
            File(Path.Combine(root, "home", "docs", "README.md")),
            File(Path.Combine(root, "work", "notes.md")),
            GitHub("octo", "notes", "main", "a/README.md"),
            GitHub("octo", "notes", "main", "b/README.md"),
        ];

        Assert.Equal(
            [$"README.md — work{sep}docs", $"README.md — home{sep}docs", "notes.md", "README.md — octo/notes/a (main)", "README.md — octo/notes/b (main)"],
            RecentDocumentList.Labels(list));
    }

    [Fact(DisplayName = "A document with a front matter title is named by its title, with its folders when two read the same")]
    public void LabelsByTitle()
    {
        var root = Path.GetTempPath();
        List<RecentDocument> list =
        [
            new() { Path = Path.Combine(root, "blog", "a", "index.md"), Title = "Hello" },
            new() { Path = Path.Combine(root, "blog", "b", "index.md"), Title = "Hello" },
            new() { Address = new Uri("https://example.test/c.md"), Title = "Web post" },
            new() { GitHubFile = new GitHubFile("octo", "notes", "main", "docs/d.md"), OnDefaultBranch = true, Title = "Docs" },
        ];

        Assert.Equal(
            ["Hello — a", "Hello — b", "Web post — example.test", "Docs — octo/notes"],
            RecentDocumentList.Labels(list));
    }

    [Fact(DisplayName = "Web documents of the same name and site add as much of their address as tells them apart")]
    public void WebNamesApart()
    {
        List<RecentDocument> list =
        [
            Web("https://raw.githubusercontent.com/octo/notes/main/README.zh-TW.md"),
            Web("https://raw.githubusercontent.com/octo/other/main/README.zh-TW.md"),
            Web("https://example.test/"),
        ];

        Assert.Equal(
            ["README.zh-TW.md — raw.githubusercontent.com/notes/main", "README.zh-TW.md — raw.githubusercontent.com/other/main", "example.test"],
            RecentDocumentList.Labels(list));
    }

    private static RecentDocument File(string path) => new() { Path = path };

    private static RecentDocument Web(string address) => new() { Address = new Uri(address) };

    private static RecentDocument GitHub(string owner, string repository, string branch, string path) =>
        new() { GitHubFile = new GitHubFile(owner, repository, branch, path) };
}
