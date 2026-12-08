using PolhemMd.Updates;

namespace PolhemMd.UnitTests.Updates;

public sealed class ReleaseNotesTests
{
    private const string Translated = "- New things\n- More things\n\n## 繁體中文\n\n- 新功能\n- 更多功能\n";

    [Fact(DisplayName = "The notes in the interface language are the section under its own name")]
    public void Translation()
    {
        Assert.Equal("- 新功能\n- 更多功能", ReleaseNotes.For(Translated, "繁體中文"));
    }

    [Theory(DisplayName = "A language the notes are not translated into gets the English notes before the first language heading")]
    [InlineData("English")]
    [InlineData("简体中文")]
    [InlineData("日本語")]
    public void English(string language)
    {
        Assert.Equal("- New things\n- More things", ReleaseNotes.For(Translated, language));
    }

    [Fact(DisplayName = "Notes published before the translations are shown as they are, in every language")]
    public void Untranslated()
    {
        Assert.Equal("- New things", ReleaseNotes.For("- New things\r\n", "繁體中文"));
    }

    [Fact(DisplayName = "A heading that is not a language's own name stays in the notes")]
    public void OtherHeading()
    {
        Assert.Equal("## Fixes\n- One fix", ReleaseNotes.For("## Fixes\n- One fix", "English"));
    }
}
