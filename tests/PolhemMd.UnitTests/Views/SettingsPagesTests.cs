using Avalonia.Headless.XUnit;
using PolhemMd.Credentials;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class SettingsPagesTests
{
    [AvaloniaFact(DisplayName = "Sites to load images from are added from a name or an address, refused when the text names none, and removed")]
    public void TrustedImageSites()
    {
        var settings = new AppSettings();
        var saves = 0;
        var editor = new TrustedImageSitesEditor(settings, () => saves++);

        editor.Add("https://img.shields.io/badge/a-b-green");
        editor.Add("IMG.shields.io");
        editor.Add("not a site");
        Assert.True(editor.ShowsError);
        editor.Add("sonarcloud.io");
        Assert.False(editor.ShowsError);
        Assert.Equal(["img.shields.io", "sonarcloud.io"], settings.TrustedImageSites);

        editor.Remove("IMG.SHIELDS.IO");
        Assert.Equal(["sonarcloud.io"], editor.Sites);
        Assert.Equal(3, saves);
    }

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

    [AvaloniaFact(DisplayName = "Where the store lets the user choose, the page offers to keep the keys in place of the note, and saving applies the choice")]
    public async Task KeepKeysChoice()
    {
        var settings = new AppSettings { Models = [new ModelSettings { Name = "Local", BaseUrl = "http://localhost:11434/v1", ModelName = "llama" }] };
        var store = new SiteCredentialStore(new MapStorage());
        var page = new ModelSettingsPage(settings);
        var edited = 0;
        page.Edited += (_, _) => edited++;

        await page.LoadKeysAsync(store);
        Assert.True(page.KeepKeys.IsVisible);
        Assert.False(page.KeyNote.IsVisible);
        Assert.True(page.KeepKeys.IsChecked);
        Assert.Equal(0, edited);

        page.KeepKeys.IsChecked = false;
        Assert.Equal(1, edited);
        page.Apply(settings, store);
        Assert.False(store.KeepsSecrets);

        var plain = new ModelSettingsPage(settings);
        await plain.LoadKeysAsync(new InMemoryCredentialStore());
        Assert.False(plain.KeepKeys.IsVisible);
        Assert.True(plain.KeyNote.IsVisible);
    }

    private sealed class MapStorage : Dictionary<string, string>, ISiteStorage
    {
        public string? Get(string key) => TryGetValue(key, out var value) ? value : null;

        public void Set(string key, string value) => this[key] = value;

        void ISiteStorage.Remove(string key) => Remove(key);
    }
}
