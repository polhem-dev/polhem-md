using PolhemMd.Documents;

namespace PolhemMd.UnitTests.Documents;

public sealed class ImageNamesTests
{
    private static readonly DateTime s_time = new(2026, 12, 3, 15, 30, 12);

    [Fact(DisplayName = "An image without a name, such as a screenshot, is named by the date and time, as PNG")]
    public void Screenshot() =>
        Assert.Equal("image-20261203-153012.png", ImageNames.Choose(null, s_time, _ => false));

    [Theory(DisplayName = "An image file keeps its own name, in characters every system and a link take")]
    [InlineData("diagram.PNG", "diagram.png")]
    [InlineData("架構圖 (v2).jpg", "架構圖 (v2).jpg")]
    [InlineData("shot: #1 of 50%.png", "shot- -1 of 50-.png")]
    [InlineData(".png", "image-20261203-153012.png")]
    public void OwnName(string original, string expected) =>
        Assert.Equal(expected, ImageNames.Choose(original, s_time, _ => false));

    [Fact(DisplayName = "A name taken gets the next number after it")]
    public void Numbers()
    {
        var taken = new HashSet<string>(StringComparer.Ordinal) { "a.png", "a-2.png" };

        Assert.Equal("a-3.png", ImageNames.Choose("a.png", s_time, taken.Contains));
    }

    [Theory(DisplayName = "The Markdown links the image in the images folder, its name read in its place")]
    [InlineData("shot.png", "![shot](images/shot.png)")]
    [InlineData("my shot (1).png", "![my shot (1)](<images/my shot (1).png>)")]
    [InlineData("a[b].png", @"![a\[b\]](images/a[b].png)")]
    public void Markdown(string name, string expected) =>
        Assert.Equal(expected, ImageNames.Markdown(name));

    [Theory(DisplayName = "Image files are told by their extension")]
    [InlineData("a.png", true)]
    [InlineData("B.JPEG", true)]
    [InlineData("c.svg", true)]
    [InlineData("notes.md", false)]
    [InlineData("archive.zip", false)]
    public void IsImageFile(string path, bool expected) =>
        Assert.Equal(expected, ImageNames.IsImageFile(path));
}
