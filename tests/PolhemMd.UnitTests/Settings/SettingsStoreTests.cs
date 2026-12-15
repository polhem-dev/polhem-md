using PolhemMd.Settings;

namespace PolhemMd.UnitTests.Settings;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact(DisplayName = "Settings that were saved load back the same")]
    public void RoundTrip()
    {
        var store = new SettingsStore(Path.Combine(_temp.Path, "settings.json"));
        var settings = new AppSettings
        {
            Theme = ThemePreference.Dark,
            AutoSave = false,
            Mode = DocumentMode.Edit,
            SplitPreview = false,
            ShowSidebar = false,
            EditorFont = EditorFont.Serif,
            EditorFontSize = 18,
            ReadingWidth = ReadingWidth.Full,
            Language = "ja-JP",
            RecentWorkspaces = [new SavedWorkspace { Folder = "/notes" }, new SavedWorkspace { Owner = "o", Repository = "r", Branch = "dev" }],
            Models = [new ModelSettings { Name = "Local", BaseUrl = "http://localhost:11434/v1", ModelName = "llama3.2" }],
            Commands = [new CustomCommand { Name = "Newsletter", Prompt = "Rewrite for a newsletter." }],
            OpenWindows =
            [
                new SavedWindow
                {
                    Mode = DocumentMode.Edit,
                    ActiveTab = 1,
                    Workspace = new SavedWorkspace { Owner = "o", Repository = "r", Branch = "main", OnDefaultBranch = true },
                    Tabs =
                    [
                        new SavedTab { Path = "/notes/a.md", SplitPreview = false },
                        new SavedTab { GitHubFile = new PolhemMd.GitHub.GitHubFile("o", "r", "main", "docs/b.md") },
                        new SavedTab { Address = new Uri("https://example.test/c.md") },
                    ],
                },
            ],
        };
        settings.DefaultModelId = settings.Models[0].Id;
        settings.Commands[0].ModelId = settings.Models[0].Id;

        store.Save(settings);
        var loaded = store.Load();

        Assert.Equal(ThemePreference.Dark, loaded.Theme);
        Assert.False(loaded.AutoSave);
        Assert.Equal(DocumentMode.Edit, loaded.Mode);
        Assert.False(loaded.SplitPreview);
        Assert.False(loaded.ShowSidebar);
        Assert.Equal(EditorFont.Serif, loaded.EditorFont);
        Assert.Equal(18, loaded.EditorFontSize);
        Assert.Equal(ReadingWidth.Full, loaded.ReadingWidth);
        Assert.Equal("ja-JP", loaded.Language);
        Assert.Null(loaded.LastFolder);
        Assert.Equal(["/notes", "o/r"], loaded.RecentWorkspaces.Select(w => w.Folder ?? w.FullName));
        Assert.Equal("dev", loaded.RecentWorkspaces[1].Branch);
        var model = Assert.Single(loaded.Models);
        Assert.Equal(settings.Models[0].Id, model.Id);
        Assert.Equal("llama3.2", model.ModelName);
        Assert.Equal(model.Id, loaded.DefaultModelId);
        var window = Assert.Single(loaded.OpenWindows);
        Assert.Equal((DocumentMode.Edit, 1), (window.Mode, window.ActiveTab));
        Assert.Equal(("o", "r", "main", true), (window.Workspace?.Owner, window.Workspace?.Repository, window.Workspace?.Branch, window.Workspace?.OnDefaultBranch));
        Assert.Equal(("/notes/a.md", false), (window.Tabs[0].Path, window.Tabs[0].SplitPreview));
        Assert.Equal(new PolhemMd.GitHub.GitHubFile("o", "r", "main", "docs/b.md"), window.Tabs[1].GitHubFile);
        Assert.Equal(new Uri("https://example.test/c.md"), window.Tabs[2].Address);
        var command = Assert.Single(loaded.Commands);
        Assert.Equal(("Newsletter", "Rewrite for a newsletter.", model.Id), (command.Name, command.Prompt, command.ModelId));
    }

    [Fact(DisplayName = "The recent documents load back in their order, each by its file, GitHub file or address")]
    public void RecentDocumentsRoundTrip()
    {
        var store = new SettingsStore(Path.Combine(_temp.Path, "settings.json"));
        var settings = new AppSettings
        {
            RecentDocuments =
            [
                new RecentDocument { Path = "/notes/a.md", Bookmark = "Ym9va21hcms=" },
                new RecentDocument { GitHubFile = new PolhemMd.GitHub.GitHubFile("o", "r", "next", "docs/b.md"), OnDefaultBranch = true },
                new RecentDocument { Address = new Uri("https://example.test/c.md") },
            ],
        };

        store.Save(settings);
        var loaded = store.Load().RecentDocuments;

        Assert.Equal(3, loaded.Count);
        Assert.Equal(("/notes/a.md", "Ym9va21hcms="), (loaded[0].Path, loaded[0].Bookmark));
        Assert.Equal(new PolhemMd.GitHub.GitHubFile("o", "r", "next", "docs/b.md"), loaded[1].GitHubFile);
        Assert.True(loaded[1].OnDefaultBranch);
        Assert.Equal(new Uri("https://example.test/c.md"), loaded[2].Address);
        Assert.Null(loaded[2].Path);
    }

    [Theory(DisplayName = "A view mode saved by an earlier version is read as Read or Edit, with or without the preview beside the editor")]
    [InlineData("PreviewOnly", "Read", true)]
    [InlineData("EditorOnly", "Edit", false)]
    [InlineData("Split", "Edit", true)]
    public void ReadsEarlierViewMode(string viewMode, string mode, bool splitPreview)
    {
        var path = Path.Combine(_temp.Path, "settings.json");
        File.WriteAllText(path, $$"""{"viewMode":"{{viewMode}}"}""");
        var store = new SettingsStore(path);

        var loaded = store.Load();
        Assert.Equal((Enum.Parse<DocumentMode>(mode), splitPreview), (loaded.Mode, loaded.SplitPreview));

        store.Save(loaded);
        Assert.DoesNotContain("viewMode", File.ReadAllText(path), StringComparison.Ordinal);
    }

    [Fact(DisplayName = "The default model is the one chosen while it is usable, and otherwise the first usable one")]
    public void DefaultModel()
    {
        var incomplete = new ModelSettings { Name = "Draft" };
        var first = new ModelSettings { Name = "First", BaseUrl = "http://localhost:1/v1", ModelName = "a" };
        var second = new ModelSettings { Name = "Second", BaseUrl = "http://localhost:2/v1", ModelName = "b" };
        var settings = new AppSettings { Models = [incomplete, first, second] };

        Assert.Same(first, settings.DefaultModel);
        settings.DefaultModelId = second.Id;
        Assert.Same(second, settings.DefaultModel);
        Assert.Same(first, settings.ModelOrDefault(first.Id));
        Assert.Same(second, settings.ModelOrDefault("removed"));
        settings.DefaultModelId = incomplete.Id;
        Assert.Same(first, settings.DefaultModel);
        Assert.Null(new AppSettings().DefaultModel);
    }

    [Fact(DisplayName = "The settings file holds no API key or derived values, and names the theme in words")]
    public void FileHasNoSecret()
    {
        var path = Path.Combine(_temp.Path, "settings.json");
        new SettingsStore(path).Save(new AppSettings
        {
            Theme = ThemePreference.Light,
            Models = [new ModelSettings { Name = "OpenAI", BaseUrl = "https://api.openai.com/v1", ModelName = "m" }],
        });

        var json = File.ReadAllText(path);

        Assert.DoesNotContain("key", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"defaultModel\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("credentialAccount", json, StringComparison.Ordinal);
        Assert.DoesNotContain("isComplete", json, StringComparison.Ordinal);
        Assert.Contains("\"theme\": \"Light\"", json, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "A missing or damaged settings file gives the defaults")]
    public void DefaultsWhenUnreadable()
    {
        var path = Path.Combine(_temp.Path, "settings.json");
        var store = new SettingsStore(path);
        Assert.True(store.Load().AutoSave);

        File.WriteAllText(path, "{ not json");
        var loaded = store.Load();

        Assert.Equal(ThemePreference.System, loaded.Theme);
        Assert.Equal(ReadingWidth.Standard, loaded.ReadingWidth);
        Assert.Empty(loaded.Models);
    }

    [Theory(DisplayName = "A model is complete with an http or https base URL, or Apple's on-device address, and a model name")]
    [InlineData("https://api.openai.com/v1", "gpt", true)]
    [InlineData("http://localhost:11434/v1", "llama3.2", true)]
    [InlineData("apple:on-device", "apple-on-device", true)]
    [InlineData("apple:elsewhere", "x", false)]
    [InlineData("ftp://example.com", "x", false)]
    [InlineData("not a url", "x", false)]
    [InlineData("https://api.openai.com/v1", "", false)]
    public void ModelIsComplete(string baseUrl, string modelName, bool expected) =>
        Assert.Equal(expected, new ModelSettings { BaseUrl = baseUrl, ModelName = modelName }.IsComplete);

    [Theory(DisplayName = "Only Apple's on-device address stands for the on-device model")]
    [InlineData("apple:on-device", true)]
    [InlineData(" APPLE:on-device ", true)]
    [InlineData("http://localhost:11434/v1", false)]
    public void AppleOnDevice(string baseUrl, bool expected) =>
        Assert.Equal(expected, new ModelSettings { BaseUrl = baseUrl, ModelName = "m" }.IsAppleOnDevice);
}
