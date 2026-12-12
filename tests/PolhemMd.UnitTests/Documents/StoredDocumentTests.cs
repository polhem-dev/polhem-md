using System.Text;
using PolhemMd.Documents;
using PolhemMd.Settings;

namespace PolhemMd.UnitTests.Documents;

public sealed class StoredDocumentTests
{
    [Fact(DisplayName = "A file handed without a path is read through the system and named by the file")]
    public async Task Reads()
    {
        var file = new MemoryStoredFile("notes.md", "﻿# Notes"u8.ToArray() is var b ? Encoding.UTF8.GetPreamble().Concat("# Notes"u8.ToArray()).ToArray() : b);

        var document = await MarkdownDocument.LoadStoredAsync(file, TestContext.Current.CancellationToken);

        Assert.Equal("# Notes", document.Text);
        Assert.True(document.Saved.HasByteOrderMark);
        Assert.Same(file, document.Stored);
        Assert.Null(document.Path);
        Assert.Equal("notes.md", document.DisplayName);
        Assert.False(document.IsDirty);
    }

    [Fact(DisplayName = "Saving writes the text back through the system, keeping its byte order mark")]
    public async Task Saves()
    {
        var file = new MemoryStoredFile("notes.md", [.. Encoding.UTF8.GetPreamble(), .. "a"u8.ToArray()]);
        var document = await MarkdownDocument.LoadStoredAsync(file, TestContext.Current.CancellationToken);
        document.Text = "b";

        await document.SaveStoredAsync(TestContext.Current.CancellationToken);

        Assert.Equal([.. Encoding.UTF8.GetPreamble(), .. "b"u8.ToArray()], file.Bytes);
        Assert.False(document.IsDirty);
    }

    [Fact(DisplayName = "Saving as a file with a path leaves the file handed without one")]
    public async Task SaveAsPath()
    {
        using var temp = new TempDirectory();
        var document = await MarkdownDocument.LoadStoredAsync(new MemoryStoredFile("notes.md", "a"u8.ToArray()), TestContext.Current.CancellationToken);

        document.SaveAs(Path.Combine(temp.Path, "copy.md"));

        Assert.Null(document.Stored);
        Assert.Equal("copy.md", document.DisplayName);
    }

    [Fact(DisplayName = "Saving as a file handed without a path makes it the document's file")]
    public async Task SaveAsStored()
    {
        var document = MarkdownDocument.CreateUntitled();
        document.Text = "new";
        var file = new MemoryStoredFile("new.md", []);

        await document.SaveAsStoredAsync(file, TestContext.Current.CancellationToken);

        Assert.Same(file, document.Stored);
        Assert.Equal("new"u8.ToArray(), file.Bytes);
        Assert.False(document.IsDirty);
    }

    [Fact(DisplayName = "The recent list keeps such a file by its bookmark and shows it by its name")]
    public async Task Recent()
    {
        var document = await MarkdownDocument.LoadStoredAsync(new MemoryStoredFile("notes.md", "a"u8.ToArray(), "content://a"), TestContext.Current.CancellationToken);
        var recent = new RecentDocument();
        var again = new RecentDocument();
        var other = new RecentDocument { Path = "/notes.md" };

        Assert.True(recent.TrySetPlace(document));
        Assert.True(again.TrySetPlace(document));

        Assert.Equal("content://a", recent.StoredBookmark);
        Assert.Equal("notes.md", recent.StoredName);
        Assert.True(recent.IsSamePlace(again));
        Assert.False(recent.IsSamePlace(other));
        Assert.False(other.IsSamePlace(recent));
        Assert.Equal(["notes.md"], RecentDocumentList.Labels([recent]));
    }

    [Fact(DisplayName = "A file handed without a bookmark is not kept, as it could not be found again")]
    public async Task NoBookmark()
    {
        var document = await MarkdownDocument.LoadStoredAsync(new MemoryStoredFile("notes.md", "a"u8.ToArray(), bookmark: null), TestContext.Current.CancellationToken);

        Assert.False(new RecentDocument().TrySetPlace(document));
    }
}
