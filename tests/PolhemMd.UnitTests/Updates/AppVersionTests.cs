using PolhemMd.Updates;

namespace PolhemMd.UnitTests.Updates;

public sealed class AppVersionTests
{
    [Theory(DisplayName = "A tag or version text names a version of three parts, ignoring a leading v and a suffix")]
    [InlineData("v0.4.0", "0.4.0")]
    [InlineData("0.4.0", "0.4.0")]
    [InlineData("V1.2", "1.2.0")]
    [InlineData(" v0.10.3 ", "0.10.3")]
    [InlineData("v1.0.0-beta.1", "1.0.0")]
    [InlineData("0.3.0+abc123", "0.3.0")]
    public void Parses(string text, string expected) => Assert.Equal(Version.Parse(expected), AppVersion.Parse(text));

    [Theory(DisplayName = "A text that names no version is none")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("latest")]
    [InlineData("v1")]
    [InlineData("v")]
    public void ParsesNothing(string? text) => Assert.Null(AppVersion.Parse(text));

    [Fact(DisplayName = "0.10.0 is newer than 0.9.0, as numbers and not as text")]
    public void ComparesAsNumbers() => Assert.True(AppVersion.Parse("v0.10.0") > AppVersion.Parse("v0.9.0"));

    [Fact(DisplayName = "The running version is the one the app was built as, without the commit")]
    public void RunningVersion()
    {
        Assert.DoesNotContain('+', AppVersion.Text);
        Assert.Equal(AppVersion.Parse(AppVersion.Text), AppVersion.Current);
    }
}
