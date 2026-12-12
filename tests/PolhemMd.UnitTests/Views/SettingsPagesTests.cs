using Avalonia.Headless.XUnit;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class SettingsPagesTests
{
    [AvaloniaFact(DisplayName = "A command without a name, or without an instruction, cannot be saved, and says why")]
    public void CommandValidation()
    {
        var settings = new AppSettings { Commands = [new CustomCommand { Name = "", Prompt = "Do it." }] };
        Assert.Equal("Enter a name for the command.", new CommandSettingsPage(settings, () => []).Validate());

        settings.Commands = [new CustomCommand { Name = "Pirate", Prompt = " " }];
        Assert.Contains("Pirate", new CommandSettingsPage(settings, () => []).Validate(), StringComparison.Ordinal);

        settings.Commands = [new CustomCommand { Name = "Pirate", Prompt = "Talk like a pirate." }];
        Assert.Null(new CommandSettingsPage(settings, () => []).Validate());
    }

    [AvaloniaFact(DisplayName = "A model needs an http address and a model name to be saved, and is named by what it has")]
    public void ModelValidation()
    {
        var settings = new AppSettings { Models = [new ModelSettings { Name = "", BaseUrl = "ftp://x", ModelName = "llama" }] };
        var page = new ModelSettingsPage(settings);
        Assert.StartsWith("llama: ", page.Validate(), StringComparison.Ordinal);
        Assert.Equal("llama", Assert.Single(page.Models()).Name);

        settings.Models = [new ModelSettings { Name = "Local", BaseUrl = "http://localhost:11434/v1", ModelName = "" }];
        Assert.StartsWith("Local: ", new ModelSettingsPage(settings).Validate(), StringComparison.Ordinal);

        settings.Models = [new ModelSettings { Name = "", BaseUrl = "http://localhost:11434/v1", ModelName = "" }];
        page = new ModelSettingsPage(settings);
        Assert.NotNull(page.Validate());
        Assert.Equal("New model", Assert.Single(page.Models()).Name);

        settings.Models = [new ModelSettings { Name = "Local", BaseUrl = "http://localhost:11434/v1", ModelName = "llama" }];
        Assert.Null(new ModelSettingsPage(settings).Validate());
    }

    [AvaloniaFact(DisplayName = "In a web page, a model on a local server says which address the server must allow; a hosted service, or the app outside a browser, says nothing of it")]
    public void LocalServerNote()
    {
        var settings = new AppSettings { Models = [new ModelSettings { Name = "Local", BaseUrl = "http://localhost:11434/v1", ModelName = "llama" }] };
        var note = new ModelSettingsPage(settings, "https://md.polhem.dev").LocalServerNote;
        Assert.NotNull(note);
        Assert.Contains("OLLAMA_ORIGINS", note, StringComparison.Ordinal);
        Assert.Contains("https://md.polhem.dev", note, StringComparison.Ordinal);

        Assert.Null(new ModelSettingsPage(settings).LocalServerNote);
        settings.Models = [new ModelSettings { Name = "OpenAI", BaseUrl = "https://api.openai.com/v1", ModelName = "gpt" }];
        Assert.Null(new ModelSettingsPage(settings, "https://md.polhem.dev").LocalServerNote);
    }
}
