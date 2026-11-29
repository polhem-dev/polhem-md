using PolhemMd.AI;
using PolhemMd.Settings;

namespace PolhemMd.UnitTests.AI;

public sealed class CommandLibraryTests
{
    [Fact(DisplayName = "The user's commands follow the built-in ones, and one without a name or an instruction is left out")]
    public void All()
    {
        var settings = new AppSettings
        {
            Commands =
            [
                new CustomCommand { Name = " Newsletter ", Prompt = "Rewrite for a newsletter.", ModelId = "m1" },
                new CustomCommand { Name = "No prompt", Prompt = " " },
                new CustomCommand { Name = "", Prompt = "No name" },
            ],
        };

        var commands = CommandLibrary.All(settings);

        Assert.Equal(CommandLibrary.BuiltIn, commands.Take(CommandLibrary.BuiltIn.Count));
        var own = Assert.Single(commands.Skip(CommandLibrary.BuiltIn.Count));
        Assert.Equal(new AssistCommand("Newsletter", "Rewrite for a newsletter.", "m1"), own);
    }

    [Fact(DisplayName = "Commands match by name, those starting with the text first")]
    public void Match()
    {
        AssistCommand[] commands = [new("Make a Table", "t"), new("Translate", "x"), new("Shorten", "s")];

        Assert.Equal(commands, CommandLibrary.Match(commands, " "));
        Assert.Equal(["Translate", "Make a Table", "Shorten"], CommandLibrary.Match(commands, "t").Select(c => c.Name));
        Assert.Empty(CommandLibrary.Match(commands, "shorten this and add a title"));
    }

    [Theory(DisplayName = "A command's name in the chat has no white space or slash")]
    [InlineData("Fix Grammar", "fix-grammar")]
    [InlineData("/Newsletter  tone ", "newsletter-tone")]
    [InlineData("翻譯 成 日文", "翻譯-成-日文")]
    public void SlashName(string name, string expected) => Assert.Equal(expected, new AssistCommand(name, "p").SlashName);
}
