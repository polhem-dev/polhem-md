using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

/// <summary>Adding, filling, removing and choosing the default of models on the Models page, and what saving keeps.</summary>
public sealed class ModelSettingsEditingTests
{
    private static ModelSettings Model(string name) =>
        new() { Name = name, BaseUrl = "http://localhost:11434/v1", ModelName = "llama" };

    // A text box says it changed in a job of its own.
    private static void Type(TextBox box, string text)
    {
        box.Text = text;
        Dispatcher.UIThread.RunJobs();
    }

    private static Button IconButton(ModelSettingsPage page, string name) =>
        page.GetLogicalDescendants().OfType<Button>().Single(b => ToolTip.GetTip(b) as string == Loc.T(name));

    private static TextBox Box(ModelSettingsPage page, string placeholder) =>
        page.GetLogicalDescendants().OfType<TextBox>().Single(t => t.PlaceholderText == placeholder);

    private static TextBox KeyBox(ModelSettingsPage page) =>
        page.GetLogicalDescendants().OfType<TextBox>().Single(t => t.PasswordChar != default);

    private static ListBox List(ModelSettingsPage page) => page.GetLogicalDescendants().OfType<ListBox>().Single();

    private static CheckBox DefaultBox(ModelSettingsPage page) =>
        page.GetLogicalDescendants().OfType<CheckBox>().Single(c => c.Content as string == Loc.T(nameof(Strings.Model_UseByDefault)));

    [AvaloniaFact(DisplayName = "A model added from a template takes its address and model name, and saving keeps it as the default with its key")]
    public async Task AddsFromTemplate()
    {
        var settings = new AppSettings();
        var store = new InMemoryCredentialStore();
        var page = new ModelSettingsPage(settings);
        await page.LoadKeysAsync(store);
        var edited = 0;
        page.Edited += (_, _) => edited++;

        Dialogs.Click(IconButton(page, nameof(Strings.Model_Add)));
        var ollama = ModelPreset.All.Single(p => p.Name == "Ollama");
        page.GetLogicalDescendants().OfType<ComboBox>().Single().SelectedIndex = ModelPreset.All.ToList().IndexOf(ollama) + 1;
        Dispatcher.UIThread.RunJobs();
        Dispatcher.UIThread.RunJobs();
        Type(KeyBox(page), " secret ");

        Assert.True(edited > 0);
        Assert.Equal("Ollama", Box(page, Loc.T(nameof(Strings.Model_NamePlaceholder))).Text);
        Assert.Equal(ollama.BaseUrl, Box(page, "https://api.openai.com/v1").Text);
        Assert.Equal(ollama.ModelName, Box(page, Loc.T(nameof(Strings.Model_ModelPlaceholder))).Text);
        Assert.Null(page.Validate());
        page.Apply(settings, store);

        var saved = Assert.Single(settings.Models);
        Assert.Equal(("Ollama", ollama.BaseUrl, ollama.ModelName), (saved.Name, saved.BaseUrl, saved.ModelName));
        Assert.Equal(saved.Id, settings.DefaultModelId);
        Assert.Equal("secret", store.Get(saved.CredentialAccount));
    }

    [AvaloniaFact(DisplayName = "Removing the default model makes the next one the default, and saving takes the removed model's key out of the store")]
    public async Task RemovesDefault()
    {
        var first = Model("First");
        var second = Model("Second");
        var settings = new AppSettings { Models = [first, second], DefaultModelId = first.Id };
        var store = new InMemoryCredentialStore();
        store.Set(first.CredentialAccount, "k1");
        store.Set(second.CredentialAccount, "k2");
        var page = new ModelSettingsPage(settings);
        await page.LoadKeysAsync(store);

        List(page).SelectedIndex = 0;
        Dialogs.Click(IconButton(page, nameof(Strings.Model_Remove)));
        page.Apply(settings, store);

        Assert.Equal(second.Id, Assert.Single(settings.Models).Id);
        Assert.Equal(second.Id, settings.DefaultModelId);
        Assert.Null(store.Get(first.CredentialAccount));
        Assert.Equal("k2", store.Get(second.CredentialAccount));
        Assert.Equal(["Second"], page.Models().Select(m => m.Name));
    }

    [AvaloniaFact(DisplayName = "Clearing a model's key takes it out of the store on save, and removing with nothing chosen changes nothing")]
    public async Task ClearsKey()
    {
        var model = Model("Local");
        var settings = new AppSettings { Models = [model] };
        var store = new InMemoryCredentialStore();
        store.Set(model.CredentialAccount, "k1");
        var page = new ModelSettingsPage(settings);
        await page.LoadKeysAsync(store);

        Assert.Equal("k1", KeyBox(page).Text);
        Type(KeyBox(page), string.Empty);
        page.Apply(settings, store);
        Assert.Null(store.Get(model.CredentialAccount));

        List(page).SelectedIndex = -1;
        Dialogs.Click(IconButton(page, nameof(Strings.Model_Remove)));
        Assert.Single(page.Models());
    }

    [AvaloniaFact(DisplayName = "Checking Use by default on another model makes it the default, and the default cannot be unchecked where it is")]
    public void ChoosesDefault()
    {
        var first = Model("First");
        var second = Model("Second");
        var settings = new AppSettings { Models = [first, second], DefaultModelId = first.Id };
        var page = new ModelSettingsPage(settings);

        List(page).SelectedIndex = 1;
        Assert.False(DefaultBox(page).IsChecked);
        DefaultBox(page).IsChecked = true;
        Assert.Equal(Loc.F(nameof(Strings.Model_Default), "Second"), List(page).Items[1]);

        DefaultBox(page).IsChecked = false;
        Assert.True(DefaultBox(page).IsChecked);
        page.Apply(settings, null);
        Assert.Equal(second.Id, settings.DefaultModelId);
    }
}
