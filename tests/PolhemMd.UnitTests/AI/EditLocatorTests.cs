using PolhemMd.AI;

namespace PolhemMd.UnitTests.AI;

public sealed class EditLocatorTests
{
    private const string Text = "# Title\n\nThe first paragraph.\n\nThe second paragraph.\n";

    private static ProposedEdit Edit(string original, string replacement) => new() { Original = original, Replacement = replacement };

    [Fact(DisplayName = "An edit is found where its original text is, and edits come out in document order")]
    public void FindsEditsInOrder()
    {
        var plan = EditLocator.Locate(Text, [Edit("second", "2nd"), Edit("# Title", "# Heading")]);

        Assert.Empty(plan.Problems);
        Assert.Equal([0, Text.IndexOf("second", StringComparison.Ordinal)], plan.Edits.Select(e => e.Start));
        Assert.Equal("# Heading", plan.Edits[0].Replacement);
    }

    [Fact(DisplayName = "An original that is not in the document is reported")]
    public void NotFound()
    {
        var plan = EditLocator.Locate(Text, [Edit("third paragraph", "x")]);

        Assert.Empty(plan.Edits);
        Assert.Contains("not found", Assert.Single(plan.Problems), StringComparison.Ordinal);
    }

    [Fact(DisplayName = "An original that appears more than once is reported, unless it appears once in the sent range")]
    public void Ambiguous()
    {
        var ambiguous = EditLocator.Locate(Text, [Edit("paragraph", "part")]);
        Assert.Empty(ambiguous.Edits);
        Assert.Contains("appears 2 times", Assert.Single(ambiguous.Problems), StringComparison.Ordinal);

        var second = Text.IndexOf("The second", StringComparison.Ordinal);
        var preferred = EditLocator.Locate(Text, [Edit("paragraph", "part")], (second, "The second paragraph.".Length));
        Assert.Empty(preferred.Problems);
        Assert.Equal(Text.LastIndexOf("paragraph", StringComparison.Ordinal), Assert.Single(preferred.Edits).Start);
    }

    [Fact(DisplayName = "An edit that overlaps one found before it is reported")]
    public void Overlap()
    {
        var plan = EditLocator.Locate(Text, [Edit("The first paragraph.", "One."), Edit("first", "1st")]);

        Assert.Single(plan.Edits);
        Assert.Contains("overlaps", Assert.Single(plan.Problems), StringComparison.Ordinal);
    }

    [Fact(DisplayName = "An original written with CRLF line breaks is found in a document with LF")]
    public void LineEndings()
    {
        var plan = EditLocator.Locate(Text, [Edit("# Title\r\n\r\nThe first", "# Title\r\n\r\nA first")]);

        var edit = Assert.Single(plan.Edits);
        Assert.Equal(0, edit.Start);
        Assert.Equal("# Title\n\nA first", edit.Replacement);
    }

    [Fact(DisplayName = "An edit that changes nothing is skipped, and one without an original is reported")]
    public void EmptyAndUnchanged()
    {
        var plan = EditLocator.Locate(Text, [Edit("Title", "Title"), Edit("", "new")]);

        Assert.Empty(plan.Edits);
        Assert.Single(plan.Problems);
    }
}
