using System.ComponentModel;
using PolhemMd.Documents;

namespace PolhemMd.UnitTests.Documents;

public sealed class DocumentFileTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [Theory]
    [DisplayName("A file moved over another takes its place, with or without the other deleted first, and leaves nothing once deleted")]
    [InlineData(true)]
    [InlineData(false)]
    public void MoveOver(bool deleteFirst)
    {
        var temporary = Path.Combine(_temp.Path, "new.tmp");
        var path = Path.Combine(_temp.Path, "draft.json");
        foreach (var text in new[] { "first", "second" })
        {
            File.WriteAllText(temporary, text);
            DocumentFile.MoveOver(temporary, path, deleteFirst);
            Assert.Equal(text, File.ReadAllText(path));
            Assert.False(File.Exists(temporary));
        }
        File.Delete(path);
        Assert.False(File.Exists(path));
    }
}
