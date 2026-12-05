using PolhemMd.Export;

namespace PolhemMd.UnitTests.Export;

public sealed class ExportFileTests
{
    [Theory(DisplayName = "The suggested name is the document's, with the export's extension in place of a Markdown one")]
    [InlineData("notes.md", "html", "notes.html")]
    [InlineData("README.markdown", "pdf", "README.pdf")]
    [InlineData("Untitled", "pdf", "Untitled.pdf")]
    [InlineData("v1.2 notes", "html", "v1.2 notes.html")]
    public void SuggestedName(string displayName, string extension, string expected) =>
        Assert.Equal(expected, ExportFile.SuggestedName(null, displayName, extension));

    [Theory(DisplayName = "A front matter title is the suggested name, without the characters a file name may not hold")]
    [InlineData("Hello World", "Hello World.pdf")]
    [InlineData("Part 1/2: Setup?", "Part 1 2 Setup.pdf")]
    [InlineData("Wait...", "Wait.pdf")]
    [InlineData("///", "notes.pdf")]
    public void SuggestedNameFromTitle(string title, string expected) =>
        Assert.Equal(expected, ExportFile.SuggestedName(title, "notes.md", "pdf"));
}
