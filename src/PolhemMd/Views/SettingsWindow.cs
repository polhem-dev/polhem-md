using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Credentials;
using PolhemMd.Settings;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The settings: appearance and saving, the AI models the user connects, and the user's own commands. The models are
/// optional; without one the app is a plain editor.
/// </summary>
internal sealed class SettingsWindow : Window
{
    private static readonly string[] s_themes = ["System", "Light", "Dark"];

    private readonly Workspace _workspace;
    private readonly ComboBox _theme;
    private readonly CheckBox _autoSave;
    private readonly CheckBox _markAiText;
    private readonly ModelSettingsPage _models;
    private readonly CommandSettingsPage _commands;
    private readonly TabControl _tabs;
    private readonly TextBlock _error;
    private readonly Button _save;
    private ICredentialStore? _credentials;

    public SettingsWindow(Workspace workspace)
    {
        _workspace = workspace;
        Title = "Settings";
        Width = 680;
        Height = 520;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var settings = workspace.Settings;
        _theme = new ComboBox { ItemsSource = s_themes, SelectedIndex = (int)settings.Theme, MinWidth = 160 };
        _autoSave = new CheckBox { Content = "Save changes automatically", IsChecked = settings.AutoSave };
        _markAiText = new CheckBox { Content = "Tint text written by AI until you change it", IsChecked = settings.MarkAiText };
        _models = new ModelSettingsPage(settings);
        _commands = new CommandSettingsPage(settings, () => _models.Models);
        _models.ModelsChanged += (_, _) => _commands.RefreshModels();

        var general = new StackPanel
        {
            Spacing = 14,
            Children = { SettingsLayout.Form(("Theme", _theme), (string.Empty, _autoSave), (string.Empty, _markAiText)) },
        };
        var models = new DockPanel();
        var modelsIntro = SettingsLayout.Note(
            "Optional. Connect any service with an OpenAI-compatible Chat Completions API, such as OpenAI, "
            + "OpenRouter, or a local Ollama or LM Studio server. Requests go straight from this computer to the "
            + "address you enter; Polhem MD has no server of its own and collects nothing.");
        modelsIntro.Margin = new Thickness(0, 0, 0, 14);
        DockPanel.SetDock(modelsIntro, Dock.Top);
        models.Children.Add(modelsIntro);
        models.Children.Add(_models);

        _tabs = new TabControl
        {
            Items =
            {
                Tab("General", general),
                Tab("Models", models),
                Tab("Commands", _commands),
            },
        };

        _error = AppTheme.Bind(new TextBlock { TextWrapping = TextWrapping.Wrap, IsVisible = false, Margin = new Thickness(0, 0, 0, AppTheme.Space2) }, TextBlock.ForegroundProperty, AppTheme.ErrorText);
        _save = new Button { Content = "Save", MinWidth = 84, IsDefault = true, HorizontalContentAlignment = HorizontalAlignment.Center, IsEnabled = false };
        _save.Classes.Add("accent");
        _save.Click += (_, _) => Save();
        var cancel = new Button { Content = "Cancel", MinWidth = 84, IsCancel = true, HorizontalContentAlignment = HorizontalAlignment.Center };
        cancel.Click += (_, _) => Close();

        var footer = new StackPanel
        {
            Margin = new Thickness(24, 0, 24, 18),
            Children =
            {
                _error,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, _save } },
            },
        };
        var root = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);
        root.Children.Add(_tabs);
        Content = root;

        _ = LoadKeysAsync();
    }

    /// <summary>Opens the settings on the models page.</summary>
    public void ShowModels() => _tabs.SelectedIndex = 1;

    private async Task LoadKeysAsync()
    {
        _credentials = await _workspace.CredentialStore;
        if (_models.LoadKeys(_credentials) is { } error)
        {
            ShowError(error);
        }
        _save.IsEnabled = true;
    }

    private void Save()
    {
        var settings = _workspace.Settings;
        if (_models.Validate() is { } modelError)
        {
            _tabs.SelectedIndex = 1;
            ShowError(modelError);
            return;
        }
        if (_commands.Validate() is { } commandError)
        {
            _tabs.SelectedIndex = 2;
            ShowError(commandError);
            return;
        }
        try
        {
            _models.Apply(settings, _credentials);
        }
        catch (CredentialStoreException ex)
        {
            _tabs.SelectedIndex = 1;
            ShowError(ex.Message);
            return;
        }
        _commands.Apply(settings);
        settings.Theme = (ThemePreference)Math.Max(0, _theme.SelectedIndex);
        settings.AutoSave = _autoSave.IsChecked == true;
        settings.MarkAiText = _markAiText.IsChecked == true;
        _workspace.OnSettingsChanged();
        Close();
    }

    private void ShowError(string message)
    {
        _error.Text = message;
        _error.IsVisible = true;
    }

    private static TabItem Tab(string header, Control content) =>
        new()
        {
            // The Fluent theme's tab headers are sized for a page title; a settings window wants smaller ones.
            Header = new TextBlock { Text = header, FontSize = 16 },
            Content = new Border { Padding = new Thickness(24, 16, 24, 12), Child = content },
        };
}
