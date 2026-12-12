using PolhemMd.Folders;
using PolhemMd.Settings;
using PolhemMd.UnitTests.Documents;
using PolhemMd.Workspaces;

namespace PolhemMd.UnitTests.Folders;

public sealed class StoredFolderListingTests
{
    [Fact(DisplayName = "A folder handed without a path is listed with the same rules as a folder on disk")]
    public async Task SameRules()
    {
        var root = new MemoryStoredFolder("notes", "content://notes");
        root.File("b.md").File("A.md").File("image.png").File(".hidden.md");
        root.Folder("sub").File("c.markdown");
        root.Folder("empty").File("readme.txt");
        root.Folder("node_modules").File("d.md");
        root.Folder(".git").File("e.md");

        var listing = await StoredFolderListing.ReadAsync(root, TestContext.Current.CancellationToken);

        Assert.Equal(["sub", "A.md", "b.md"], listing.Entries.Select(e => e.Name));
        Assert.True(listing.Entries[0].IsDirectory);
        Assert.Equal("content://notes/sub/c.markdown", Assert.Single(listing.Entries[0].Children).FullPath);
        Assert.Equal(["content://notes/A.md", "content://notes/b.md", "content://notes/sub/c.markdown"], listing.Files.Keys.Order(StringComparer.Ordinal));
    }

    [Fact(DisplayName = "A folder below that cannot be read is left out, while the folder picked must be read")]
    public async Task UnreadableFolders()
    {
        var root = new MemoryStoredFolder("notes", "content://notes").File("a.md");
        root.Folder("locked", fails: true);

        var listing = await StoredFolderListing.ReadAsync(root, TestContext.Current.CancellationToken);

        Assert.Equal(["a.md"], listing.Entries.Select(e => e.Name));
        await Assert.ThrowsAsync<IOException>(() => StoredFolderListing.ReadAsync(
            new MemoryStoredFolder("gone", "content://gone") { Fails = true }, TestContext.Current.CancellationToken));
    }

    [Fact(DisplayName = "The workspace holds the documents of its files, and is the same place as the folder by its key")]
    public async Task Workspace()
    {
        var root = new MemoryStoredFolder("notes", "content://notes", "bookmark").File("a.md");
        var listing = await StoredFolderListing.ReadAsync(root, TestContext.Current.CancellationToken);
        var workspace = new StoredFolderWorkspace(root) { Files = listing.Files };
        var document = await PolhemMd.Documents.MarkdownDocument.LoadStoredAsync(listing.Files["content://notes/a.md"], TestContext.Current.CancellationToken);
        var elsewhere = await PolhemMd.Documents.MarkdownDocument.LoadStoredAsync(new MemoryStoredFile("a.md", []), TestContext.Current.CancellationToken);

        Assert.Equal("notes", workspace.Name);
        Assert.True(workspace.Contains(document));
        Assert.False(workspace.Contains(elsewhere));
        Assert.True(workspace.IsSamePlace(new StoredFolderWorkspace(new MemoryStoredFolder("renamed", "content://notes"))));
        Assert.False(workspace.IsSamePlace(new FolderWorkspace("/notes")));
    }

    [Fact(DisplayName = "The recent workspaces keep such a folder by its bookmark and show it by its name")]
    public void Recent()
    {
        var saved = SavedWorkspace.From(new StoredFolderWorkspace(new MemoryStoredFolder("notes", "content://notes", "bookmark")));

        Assert.NotNull(saved);
        Assert.Equal("bookmark", saved.StoredFolderBookmark);
        Assert.True(saved.IsSamePlace(new SavedWorkspace { StoredFolderBookmark = "bookmark" }));
        Assert.False(saved.IsSamePlace(new SavedWorkspace { Folder = "/notes" }));
        Assert.Equal(("notes", string.Empty), Assert.Single(RecentWorkspaceList.Labels([saved])));
        Assert.Null(SavedWorkspace.From(new StoredFolderWorkspace(new MemoryStoredFolder("notes", "content://notes"))));
    }
}
