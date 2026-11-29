using PolhemMd.AI;

namespace PolhemMd.UnitTests.AI;

public sealed class InlineEditTests
{
    private const string Text = "# Title\n\nFirst line\nsecond line.\n\nLast paragraph.";

    [Fact(DisplayName = "A command applies to the selection when there is one")]
    public void Selection() => Assert.Equal((2, 5), InlineEdit.Target(Text, 2, 5, 7));

    [Theory(DisplayName = "Without a selection a command applies to the paragraph at the caret")]
    [InlineData(9, 9, 23)]
    [InlineData(25, 9, 23)]
    [InlineData(32, 9, 23)]
    [InlineData(48, 34, 15)]
    [InlineData(3, 0, 7)]
    public void Paragraph(int caret, int start, int length) => Assert.Equal((start, length), InlineEdit.Target(Text, 0, 0, caret));

    [Fact(DisplayName = "On a blank line there is nothing for a command to apply to")]
    public void BlankLine()
    {
        Assert.Null(InlineEdit.Target(Text, 0, 0, 8));
        Assert.Null(InlineEdit.Target("text\n", 0, 0, 5));
        Assert.Null(InlineEdit.Target(string.Empty, 0, 0, 0));
    }

    [Fact(DisplayName = "A paragraph in a file with Windows line breaks ends before the line break")]
    public void WindowsLineBreaks() => Assert.Equal((0, 15), InlineEdit.Target("Intro\r\nOne\r\nTwo\r\n\r\nEnd", 0, 0, 8));

    [Fact(DisplayName = "The reply keeps the white space the passage starts and ends with")]
    public void KeepsWhiteSpace() => Assert.Equal("  New text.\n", InlineEdit.Replacement("  Old text.\n", "\nNew text.  \n"));

    [Fact(DisplayName = "A code fence the model put around its reply is removed when the passage had none")]
    public void RemovesFence()
    {
        Assert.Equal("| a | b |\n|---|---|", InlineEdit.Replacement("a, b", "```markdown\n| a | b |\n|---|---|\n```"));
        Assert.Equal("```cs\nvar y = 2;\n```", InlineEdit.Replacement("```cs\nvar x = 1;\n```", "```cs\nvar y = 2;\n```"));
    }

    [Fact(DisplayName = "The lines the request put around the passage are removed when the model repeats them")]
    public void RemovesDelimiters() => Assert.Equal("New text.", InlineEdit.Replacement("Old text.", "-----\nNew text.\n-----"));

    [Fact(DisplayName = "The request sends the instruction and the passage, with instructions to reply with the text only")]
    public void Request()
    {
        var messages = InlineEdit.Request(" Shorten it ", "Some passage.", "notes.md");

        Assert.Equal(InlineEdit.Instructions, messages[0].Text);
        Assert.Contains("Instruction: Shorten it\n", messages[1].Text, StringComparison.Ordinal);
        Assert.Contains("-----\nSome passage.\n-----", messages[1].Text, StringComparison.Ordinal);
        Assert.Contains("notes.md", messages[1].Text, StringComparison.Ordinal);
    }
}
