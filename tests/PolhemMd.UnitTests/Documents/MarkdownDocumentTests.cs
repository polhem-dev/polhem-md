using System.Runtime.Versioning;
using System.Text;
using PolhemMd.Documents;

namespace PolhemMd.UnitTests.Documents;

public sealed class MarkdownDocumentTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact(DisplayName = "A new document is untitled, empty and clean")]
    public void NewDocument()
    {
        var document = MarkdownDocument.CreateUntitled();

        Assert.Null(document.Path);
        Assert.Equal("Untitled", document.DisplayName);
        Assert.False(document.IsDirty);
    }

    [Fact(DisplayName = "Editing the text makes the document dirty, and saving makes it clean")]
    public void EditAndSave()
    {
        var path = _temp.File("a.md", "# Title\n");
        var document = MarkdownDocument.Load(path);

        document.Text += "More\n";
        Assert.True(document.IsDirty);

        document.Save();
        Assert.False(document.IsDirty);
        Assert.Equal("# Title\nMore\n", File.ReadAllText(path));
    }

    [Fact(DisplayName = "Typing the saved text back makes the document clean again")]
    public void RevertedEditIsClean()
    {
        var document = MarkdownDocument.Load(_temp.File("a.md", "abc"));

        document.Text = "abcd";
        document.Text = "abc";

        Assert.False(document.IsDirty);
    }

    [Fact(DisplayName = "Save on a document without a file throws")]
    public void SaveUntitledThrows()
    {
        var document = MarkdownDocument.CreateUntitled();

        Assert.Throws<InvalidOperationException>(document.Save);
    }

    [Fact(DisplayName = "Save As writes the file and makes it the document's file")]
    public void SaveAs()
    {
        var document = MarkdownDocument.CreateUntitled();
        document.Text = "hello";
        var path = _temp.File(Path.Combine("new", "note.md"));

        document.SaveAs(path);

        Assert.Equal(Path.GetFullPath(path), document.Path);
        Assert.Equal("note.md", document.DisplayName);
        Assert.Equal("hello", File.ReadAllText(path));
        Assert.False(document.IsDirty);
    }

    [Fact(DisplayName = "A file with a UTF-8 byte order mark keeps it when saved, and one without stays without")]
    public void ByteOrderMarkIsKept()
    {
        var withBom = _temp.File("bom.md");
        File.WriteAllBytes(withBom, [.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes("中文")]);
        var withoutBom = _temp.File("plain.md", "plain");

        var a = MarkdownDocument.Load(withBom);
        Assert.Equal("中文", a.Text);
        a.Text = "中文字";
        a.Save();
        var b = MarkdownDocument.Load(withoutBom);
        b.Text = "changed";
        b.Save();

        Assert.True(File.ReadAllBytes(withBom).AsSpan().StartsWith(Encoding.UTF8.Preamble));
        Assert.False(File.ReadAllBytes(withoutBom).AsSpan().StartsWith(Encoding.UTF8.Preamble));
    }

    [Fact(DisplayName = "Saving leaves no temporary file beside the document")]
    public void SaveLeavesNoTemporaryFile()
    {
        var document = MarkdownDocument.Load(_temp.File("a.md", "x"));
        document.Text = "y";

        document.Save();

        Assert.Equal(["a.md"], Directory.GetFiles(_temp.Path).Select(Path.GetFileName));
    }

    [Fact(DisplayName = "A file whose folder takes no new files is saved in place, as the App Sandbox has it for a file opened alone")]
    [UnsupportedOSPlatform("windows")]
    public void SaveInFolderThatTakesNoNewFiles()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The test locks the folder with Unix permissions.");
        var folder = Path.Combine(_temp.Path, "locked");
        var path = _temp.File(Path.Combine("locked", "a.md"), "x");
        var document = MarkdownDocument.Load(path);
        document.Text = "saved in place";
        File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            document.Save();
        }
        finally
        {
            File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        Assert.Equal("saved in place", File.ReadAllText(path));
        Assert.False(document.IsDirty);
        Assert.Equal(["a.md"], Directory.GetFiles(folder).Select(Path.GetFileName));
    }

    [Fact(DisplayName = "The document's own save is not taken for a change on disk")]
    public void OwnSaveIsNotAChange()
    {
        var document = MarkdownDocument.Load(_temp.File("a.md", "x"));
        document.Text = "y";
        document.Save();

        Assert.Equal(DiskState.Unchanged, document.CheckDisk());
    }

    [Fact(DisplayName = "Another program's write is found, and accepting it replaces the text")]
    public void ExternalChangeAccepted()
    {
        var path = _temp.File("a.md", "old");
        var document = MarkdownDocument.Load(path);
        File.WriteAllText(path, "new");

        Assert.Equal(DiskState.Changed, document.CheckDisk());
        document.AcceptDiskChange();

        Assert.Equal("new", document.Text);
        Assert.False(document.IsDirty);
    }

    [Fact(DisplayName = "Keeping one's own version after a change on disk leaves the document dirty until saved")]
    public void ExternalChangeKeptOwn()
    {
        var path = _temp.File("a.md", "old");
        var document = MarkdownDocument.Load(path);
        document.Text = "mine";
        File.WriteAllText(path, "theirs");

        Assert.Equal(DiskState.Changed, document.CheckDisk());
        document.KeepOwnVersion();
        Assert.Equal("mine", document.Text);
        Assert.True(document.IsDirty);

        document.Save();
        Assert.Equal("mine", File.ReadAllText(path));
        Assert.Equal(DiskState.Unchanged, document.CheckDisk());
    }

    [Fact(DisplayName = "A deleted file is reported missing, and saving writes it again")]
    public void MissingFile()
    {
        var path = _temp.File("a.md", "x");
        var document = MarkdownDocument.Load(path);
        File.Delete(path);

        Assert.Equal(DiskState.Missing, document.CheckDisk());
        Assert.True(document.IsMissingOnDisk);

        document.Save();
        Assert.False(document.IsMissingOnDisk);
        Assert.True(File.Exists(path));
    }

    [Fact(DisplayName = "A GitHub file read to edit can be changed, reads as changed with a draft, and is clean once submitted")]
    public void GitHubDocument()
    {
        var file = new PolhemMd.GitHub.GitHubFile("octo", "notes", "main", "a.md");
        var read = new PolhemMd.GitHub.GitHubFileContent(file, new DocumentText("old", false), "blob1", "head1");

        var document = MarkdownDocument.FromGitHub(read, "draft");

        Assert.False(document.IsReadOnly);
        Assert.True(document.IsDirty);
        Assert.Null(document.Path);
        Assert.Equal(file.RawAddress, document.Address);
        Assert.Equal("a.md", document.DisplayName);

        var branch = file.On("octo", "notes", "update");
        document.TakeGitHub(new PolhemMd.GitHub.GitHubFileContent(branch, new DocumentText("draft", false), "blob2", "head2"));

        Assert.False(document.IsDirty);
        Assert.Equal(branch.RawAddress, document.Address);
    }

    [Fact(DisplayName = "A GitHub file saved as a file is no longer a GitHub file")]
    public void GitHubDocumentSavedAs()
    {
        var file = new PolhemMd.GitHub.GitHubFile("octo", "notes", "main", "a.md");
        var document = MarkdownDocument.FromGitHub(new PolhemMd.GitHub.GitHubFileContent(file, new DocumentText("old", true), "blob1", "head1"));

        document.SaveAs(Path.Combine(_temp.Path, "a.md"));

        Assert.Null(document.GitHub);
        Assert.Null(document.Address);
        Assert.False(document.IsReadOnly);
    }

    [Fact(DisplayName = "Text read from bytes keeps its byte order mark and line endings when written back")]
    public void EncodeDecode()
    {
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("a\r\nb\n")).ToArray();

        var text = DocumentFile.Decode(bytes);

        Assert.Equal(new DocumentText("a\r\nb\n", true), text);
        Assert.Equal(bytes, DocumentFile.Encode(text));
        Assert.Equal(Encoding.UTF8.GetBytes("plain"), DocumentFile.Encode(DocumentFile.Decode(Encoding.UTF8.GetBytes("plain"))));
    }

    [Fact(DisplayName = "A GitHub file submits the images waiting with it that its text still links to, beside it in the repository")]
    public void ImagesToSubmit()
    {
        var file = new PolhemMd.GitHub.GitHubFile("o", "r", "main", "docs/guide.md");
        var content = new PolhemMd.GitHub.GitHubFileContent(file, new DocumentText("# Guide\n", false), "blob1", "head1");
        var document = MarkdownDocument.FromGitHub(content, "# Guide\n\n![a](images/a.png)\n", [new PastedImage("a.png", [1])]);
        document.AddPendingImage(new PastedImage("removed.png", [2]));

        var files = document.ImagesToSubmit();

        Assert.Equal(["docs/images/a.png"], files.Keys);
        Assert.Equal([1], files["docs/images/a.png"]);

        document.TakeGitHub(content with { HeadOid = "head2" });
        Assert.Empty(document.PendingImages);
    }

    [Theory(DisplayName = "The document is named by its YAML or TOML front matter's title, and by its file name without one")]
    [InlineData("---\ntitle: Hello World\ndate: 2026-12-05\n---\n\nBody\n", "Hello World")]
    [InlineData("+++\ntitle = \"Hello TOML\"\ntags = [\"a\"]\n+++\n\nBody\n", "Hello TOML")]
    [InlineData("---\ntitle: \"  Two\\n  lines  \"\n---\n", "Two lines")]
    [InlineData("---\ntitle: \"\"\n---\n", null)]
    [InlineData("---\ndate: 2026-12-05\n---\n# Heading\n", null)]
    [InlineData("# Heading\n", null)]
    public void FrontMatterTitle(string text, string? title)
    {
        var document = MarkdownDocument.Load(_temp.File("post.md", text));

        Assert.Equal(title, document.Title);
        Assert.Equal(title ?? "post.md", document.Name);
        Assert.Equal("post.md", document.DisplayName);
    }

    [Fact(DisplayName = "The title follows the text as it is edited")]
    public void TitleFollowsEdits()
    {
        var document = MarkdownDocument.Load(_temp.File("post.md", "---\ntitle: Before\n---\n"));

        document.Text = "---\ntitle: After\n---\n";
        Assert.Equal("After", document.Name);

        document.Text = "No front matter\n";
        Assert.Equal("post.md", document.Name);
    }
}
