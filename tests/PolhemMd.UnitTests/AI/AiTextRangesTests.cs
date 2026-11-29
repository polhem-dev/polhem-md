using PolhemMd.AI;

namespace PolhemMd.UnitTests.AI;

public sealed class AiTextRangesTests
{
    [Fact(DisplayName = "Ranges that overlap or touch join into one")]
    public void AddJoins()
    {
        var ranges = new AiTextRanges();
        ranges.Add(20, 5);
        ranges.Add(0, 5);
        ranges.Add(5, 3);
        ranges.Add(22, 10);
        ranges.Add(40, 0);

        Assert.Equal([(0, 8), (20, 12)], ranges.Ranges);
    }

    [Theory(DisplayName = "An edit by the user takes its part out of the AI text and moves the ranges after it")]
    [InlineData(0, 0, 3, new[] { 13, 10 })]
    [InlineData(25, 2, 0, new[] { 10, 10 })]
    [InlineData(20, 0, 4, new[] { 10, 10 })]
    [InlineData(10, 0, 4, new[] { 14, 10 })]
    [InlineData(15, 0, 2, new[] { 10, 5, 17, 5 })]
    [InlineData(12, 3, 1, new[] { 10, 2, 13, 5 })]
    [InlineData(5, 10, 0, new[] { 5, 5 })]
    [InlineData(8, 20, 1, new int[0])]
    public void Edit(int start, int removed, int inserted, int[] expected)
    {
        var ranges = new AiTextRanges();
        ranges.Add(10, 10);

        ranges.Edit(start, removed, inserted);

        Assert.Equal(expected.Chunk(2).Select(p => (p[0], p[1])), ranges.Ranges);
    }

    [Theory(DisplayName = "The difference between two texts is the one edit between them")]
    [InlineData("abcdef", "abXcdef", 2, 0, 1)]
    [InlineData("abcdef", "abef", 2, 2, 0)]
    [InlineData("abcdef", "aXYf", 1, 4, 2)]
    [InlineData("", "new", 0, 0, 3)]
    public void Difference(string before, string after, int start, int removed, int inserted)
    {
        Assert.Equal((start, removed, inserted), AiTextRanges.Difference(before, after));
        Assert.Null(AiTextRanges.Difference(before, before));
    }
}
