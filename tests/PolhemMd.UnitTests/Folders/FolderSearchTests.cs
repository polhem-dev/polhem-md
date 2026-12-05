using PolhemMd.Folders;

namespace PolhemMd.UnitTests.Folders;

public sealed class FolderSearchTests : IDisposable
{
    private static readonly Dictionary<string, string> s_noOpenTexts = [];

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact(DisplayName = "Case is ignored unless asked to match it")]
    public void IgnoresCaseUnlessAsked()
    {
        const string text = "Polhem and polhem and POLHEM";

        Assert.Equal([0, 11, 22], FolderSearch.FindAll(text, "polhem", matchCase: false).Select(m => m.Offset));
        Assert.Equal([11], FolderSearch.FindAll(text, "polhem", matchCase: true).Select(m => m.Offset));
    }

    [Fact(DisplayName = "Matches do not overlap and are as long as the query")]
    public void MatchesDoNotOverlap()
    {
        var matches = FolderSearch.FindAll("aaaa", "aa", matchCase: false);

        Assert.Equal([(0, 2), (2, 2)], matches.Select(m => (m.Offset, m.Length)));
    }

    [Fact(DisplayName = "An empty query finds nothing")]
    public void EmptyQueryFindsNothing() => Assert.Empty(FolderSearch.FindAll("text", "", matchCase: false));

    [Fact(DisplayName = "Each match has its line, counted from 1, its column and the line's text, with any line break")]
    public void GivesLines()
    {
        const string text = "# Title\nfirst word\r\n\r\nsecond word here\rthird word";

        var matches = FolderSearch.FindAll(text, "word", matchCase: false);

        Assert.Equal([2, 4, 5], matches.Select(m => m.Line));
        Assert.Equal([6, 7, 6], matches.Select(m => m.Column));
        Assert.Equal(["first word", "second word here", "third word"], matches.Select(m => m.LineText));
    }

    [Fact(DisplayName = "Two matches on one line share the line")]
    public void TwoMatchesOnOneLine()
    {
        var matches = FolderSearch.FindAll("one\nan apple, an egg", "an", matchCase: false);

        Assert.Equal([2, 2], matches.Select(m => m.Line));
        Assert.Equal([0, 10], matches.Select(m => m.Column));
    }

    [Fact(DisplayName = "An excerpt keeps a short line whole and trims a long one around the match")]
    public void Excerpts()
    {
        var shortLine = FolderSearch.FindAll("    - find me", "find", matchCase: false)[0].Excerpt();
        Assert.Equal(("- find me", 2), shortLine);

        var line = new string('a', 100) + "needle" + new string('b', 100);
        var (text, start) = FolderSearch.FindAll(line, "needle", matchCase: false)[0].Excerpt(before: 10, after: 5);
        Assert.Equal("…" + new string('a', 10) + "needle" + new string('b', 5) + "…", text);
        Assert.Equal(11, start);
    }

    [Theory(DisplayName = "An excerpt counts the wide characters of East Asian scripts as two columns, and others as one")]
    [InlineData('\u1100', 1)]
    [InlineData('中', 1)]
    [InlineData('한', 1)]
    [InlineData('\uF900', 1)]
    [InlineData('\uFE30', 1)]
    [InlineData('Ａ', 1)]
    [InlineData('\uFFE0', 1)]
    [InlineData('a', 2)]
    public void ExcerptColumns(char ahead, int kept)
    {
        var line = new string(ahead, 5) + "needle";
        var (text, _) = FolderSearch.FindAll(line, "needle", matchCase: false)[0].Excerpt(before: 2);

        Assert.Equal("…" + new string(ahead, kept) + "needle", text);
    }

    [Fact(DisplayName = "An excerpt counts a CJK character ahead of the match as two columns, so the match stays in a narrow row")]
    public void ExcerptsCountWideCharacters()
    {
        var line = "兩個前端各提供一個元件，例如 ChatView 元件";
        var (text, start) = FolderSearch.FindAll(line, "ChatView", matchCase: false)[0].Excerpt(before: 6);

        Assert.Equal("…例如 ChatView 元件", text);
        Assert.Equal(4, start);
    }

    [Fact(DisplayName = "A match is found again in a changed text at its place, else on its line or the next with one")]
    public void FindsNearestMatch()
    {
        var wanted = FolderSearch.FindAll("a\nb word word\nc", "word", matchCase: false)[1];

        Assert.Equal(1, FolderSearch.Nearest(FolderSearch.FindAll("a\nb word word\nc", "word", false), wanted));
        Assert.Equal(0, FolderSearch.Nearest(FolderSearch.FindAll("a\nb  word\nc word", "word", false), wanted));
        Assert.Equal(1, FolderSearch.Nearest(FolderSearch.FindAll("word\nb\nc word", "word", false), wanted));
        Assert.Equal(0, FolderSearch.Nearest(FolderSearch.FindAll("word\nb\nc", "word", false), wanted));
        Assert.Equal(-1, FolderSearch.Nearest([], wanted));
    }

    [Fact(DisplayName = "Files are searched in the order the sidebar lists them, and only those with matches are given")]
    public async Task SearchesInListOrder()
    {
        _temp.File("b.md", "has the word");
        _temp.File("a.md", "nothing here");
        _temp.File(Path.Combine("docs", "guide.md"), "word\nword");
        _temp.File("notes.txt", "word");

        var results = await SearchAsync("word");

        Assert.Equal([Path.Combine("docs", "guide.md"), "b.md"], results.Select(r => Path.GetRelativePath(_temp.Path, r.FullPath)));
        Assert.Equal([2, 1], results.Select(r => r.Matches.Count));
        Assert.All(results, r => Assert.False(r.ReachedLimit));
    }

    [Fact(DisplayName = "A file open with changes not saved is searched as the tab holds it")]
    public async Task UnsavedTextTakesPrecedence()
    {
        var path = _temp.File("open.md", "old text on disk");
        _temp.File("other.md", "old text too");
        var openTexts = new Dictionary<string, string>(StringComparer.Ordinal) { [path] = "new text\nnot saved yet" };

        var results = await SearchAsync("text", openTexts);

        var open = Assert.Single(results, r => r.FullPath == path);
        Assert.Equal([1], open.Matches.Select(m => m.Line));
        Assert.Equal("new text", open.Matches[0].LineText);
        Assert.DoesNotContain(await SearchAsync("old", openTexts), r => r.FullPath == path);
    }

    [Fact(DisplayName = "A file that cannot be read is skipped")]
    public async Task SkipsUnreadableFiles()
    {
        var gone = _temp.File("gone.md", "word");
        _temp.File("kept.md", "word");
        var entries = FolderScanner.Scan(_temp.Path);
        File.Delete(gone);
        if (!OperatingSystem.IsWindows())
        {
            var locked = _temp.File("locked.md", "word");
            entries = [.. entries, new FolderEntry("locked.md", locked, false, [])];
            File.SetUnixFileMode(locked, UnixFileMode.None);
        }

        var results = new List<FolderSearchFile>();
        await foreach (var file in FolderSearch.SearchAsync(entries, "word", false, s_noOpenTexts, TestContext.Current.CancellationToken))
        {
            results.Add(file);
        }

        Assert.Equal(["kept.md"], results.Select(r => Path.GetFileName(r.FullPath)));
    }

    [Fact(DisplayName = "A cancelled search stops")]
    public async Task Cancels()
    {
        _temp.File("a.md", "word");
        _temp.File("b.md", "word");
        using var cancel = new CancellationTokenSource();
        var results = new List<FolderSearchFile>();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var file in FolderSearch.SearchAsync(FolderScanner.Scan(_temp.Path), "word", false, s_noOpenTexts, cancel.Token))
            {
                results.Add(file);
                await cancel.CancelAsync();
            }
        });

        Assert.Single(results);
    }

    [Fact(DisplayName = "A search stops at the limit of matches and says so")]
    public async Task StopsAtLimit()
    {
        _temp.File("a.md", string.Join('\n', Enumerable.Repeat("word", FolderSearch.MaxMatches - 1)));
        _temp.File("b.md", "word word");
        _temp.File("c.md", "word");

        var results = await SearchAsync("word");

        Assert.Equal(["a.md", "b.md"], results.Select(r => Path.GetFileName(r.FullPath)));
        Assert.Equal(FolderSearch.MaxMatches, results.Sum(r => r.Matches.Count));
        Assert.Equal([false, true], results.Select(r => r.ReachedLimit));
    }

    private async Task<List<FolderSearchFile>> SearchAsync(string query, IReadOnlyDictionary<string, string>? openTexts = null)
    {
        var results = new List<FolderSearchFile>();
        await foreach (var file in FolderSearch.SearchAsync(FolderScanner.Scan(_temp.Path), query, false, openTexts ?? s_noOpenTexts, TestContext.Current.CancellationToken))
        {
            results.Add(file);
        }
        return results;
    }
}
