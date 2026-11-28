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
}
