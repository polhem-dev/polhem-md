using PolhemMd.Settings;

namespace PolhemMd.UnitTests.Settings;

public sealed class RecentWorkspaceListTests
{
    [Fact(DisplayName = "A workspace opened again moves to the top, a repository whatever its branch, and the list keeps the latest")]
    public void AddsLatestFirst()
    {
        var list = new List<SavedWorkspace>();
        RecentWorkspaceList.Add(list, Folder("/a/notes"));
        RecentWorkspaceList.Add(list, Repository("o", "r", "main"));
        RecentWorkspaceList.Add(list, Folder("/a/notes/"));
        RecentWorkspaceList.Add(list, Repository("O", "R", "dev"));

        Assert.Equal(["O/R", Folder("/a/notes/").Folder], list.Select(w => w.FullName ?? w.Folder));
        Assert.Equal("dev", list[0].Branch);

        for (var i = 0; i < RecentWorkspaceList.MaxKept + 2; i++)
        {
            RecentWorkspaceList.Add(list, Folder($"/f{i}"));
        }
        Assert.Equal(RecentWorkspaceList.MaxKept, list.Count);
        Assert.Equal(Folder($"/f{RecentWorkspaceList.MaxKept + 1}").Folder, list[0].Folder);
    }

    [Fact(DisplayName = "A folder is named with its parent folder, and more of its path only where two would read the same")]
    public void FolderLabels()
    {
        var labels = RecentWorkspaceList.Labels([Folder("/u/work/notes"), Folder("/u/home/notes"), Folder("/u/docs")]);

        Assert.Equal(("notes", "work"), labels[0]);
        Assert.Equal(("notes", "home"), labels[1]);
        Assert.Equal(("docs", "u"), labels[2]);

        labels = RecentWorkspaceList.Labels([Folder("/x/a/notes"), Folder("/y/a/notes")]);
        Assert.Equal(("notes", Path.Combine("x", "a")), labels[0]);
        Assert.Equal(("notes", Path.Combine("y", "a")), labels[1]);
    }

    [Fact(DisplayName = "A repository is named with its owner, and its branch when that is not the default one")]
    public void RepositoryLabels()
    {
        var onDefault = Repository("o", "r", "main");
        onDefault.OnDefaultBranch = true;

        var labels = RecentWorkspaceList.Labels([onDefault, Repository("p", "s", "dev")]);

        Assert.Equal(("r", "o"), labels[0]);
        Assert.Equal(("s", "p · dev"), labels[1]);
        Assert.Equal("p/s (dev)", RecentWorkspaceList.FullName(Repository("p", "s", "dev")));
    }

    private static SavedWorkspace Folder(string path) => new() { Folder = path.Replace('/', Path.DirectorySeparatorChar) };

    private static SavedWorkspace Repository(string owner, string name, string branch) => new() { Owner = owner, Repository = name, Branch = branch };
}
