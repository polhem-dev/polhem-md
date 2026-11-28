using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Credentials;
using PolhemMd.Settings;

namespace PolhemMd.Views;

/// <summary>
/// The settings: appearance and saving, and the AI model the user connects. The model is optional; without one the
/// app is a plain editor.
/// </summary>
internal sealed class SettingsWindow : Window
{
    private static readonly string[] s_themes = ["System", "Light", "Dark"];
    private static readonly string[] s_presets = ["Choose a template…", .. ModelPreset.All.Select(p => p.Name)];

    private readonly Workspace _workspace;
    private readonly ComboBox _theme;
    private readonly CheckBox _autoSave;
    private readonly ComboBox _preset;
    private readonly TextBox _modelLabel;
    private readonly TextBox _baseUrl;
    private readonly TextBox _apiKey;
    private readonly TextBox _modelName;
    private readonly TextBlock _keyNote;
    private readonly TextBlock _error;
    private readonly Button _save;
    private ICredentialStore? _credentials;
    private string? _storedKey;

    public SettingsWindow(Workspace workspace)
    {
        _workspace = workspace;
        Title = "Settings";
        Width = 560;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var settings = workspace.Settings;
        var model = settings.Models.FirstOrDefault();

        _theme = new ComboBox { ItemsSource = s_themes, SelectedIndex = (int)settings.Theme, MinWidth = 160 };
        _autoSave = new CheckBox { Content = "Save changes automatically", IsChecked = settings.AutoSave };

        _preset = new ComboBox
        {
            ItemsSource = s_presets,
            SelectedIndex = 0,
            MinWidth = 200,
        };
        _preset.SelectionChanged += (_, _) => ApplyPreset();
        _modelLabel = new TextBox { Text = model?.Name, PlaceholderText = "My model" };
        _baseUrl = new TextBox { Text = model?.BaseUrl, PlaceholderText = "https://api.openai.com/v1" };
        _apiKey = new TextBox { PasswordChar = '•', PlaceholderText = "Loading…", IsEnabled = false };
        _modelName = new TextBox { Text = model?.ModelName, PlaceholderText = "The model name the service expects" };
        _keyNote = new TextBlock { TextWrapping = TextWrapping.Wrap, Opacity = 0.7, FontSize = 12 };
        _error = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.IndianRed, IsVisible = false };

        _save = new Button { Content = "Save", MinWidth = 84, IsDefault = true, HorizontalContentAlignment = HorizontalAlignment.Center };
        _save.Classes.Add("accent");
        _save.Click += (_, _) => Save();
        var cancel = new Button { Content = "Cancel", MinWidth = 84, IsCancel = true, HorizontalContentAlignment = HorizontalAlignment.Center };
        cancel.Click += (_, _) => Close();

        var general = Form(
            ("Theme", _theme),
            (string.Empty, _autoSave));

        var modelForm = Form(
            ("Template", _preset),
            ("Name", _modelLabel),
            ("Base URL", _baseUrl),
            ("API key", _apiKey),
            (string.Empty, _keyNote),
            ("Model", _modelName));

        Content = new StackPanel
        {
            Margin = new Thickness(24, 20),
            Spacing = 14,
            Children =
            {
                Heading("General"),
                general,
                new Separator(),
                Heading("AI model"),
                new TextBlock
                {
                    TextWrapping = TextWrapping.Wrap,
                    Opacity = 0.7,
                    FontSize = 12,
                    Text = "Optional. Connect any service with an OpenAI-compatible Chat Completions API, such as OpenAI, "
                        + "OpenRouter, or a local Ollama or LM Studio server. Requests go straight from this computer to the "
                        + "address you enter; Polhem MD has no server of its own and collects nothing.",
                },
                modelForm,
                _error,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, _save } },
            },
        };

        _ = LoadKeyAsync(model);
    }

    private async Task LoadKeyAsync(ModelSettings? model)
    {
        _save.IsEnabled = false;
        _credentials = await _workspace.CredentialStore;
        try
        {
            _storedKey = model is null ? null : _credentials.Get(model.CredentialAccount);
        }
        catch (CredentialStoreException ex)
        {
            ShowError(ex.Message);
        }
        _apiKey.Text = _storedKey;
        _apiKey.PlaceholderText = "Not needed for a local server";
        _apiKey.IsEnabled = true;
        _keyNote.Text = _credentials.IsPersistent
            ? $"The key is kept in {_credentials.Description}, not in the settings file."
            : "This system has no keyring, so the key is kept in memory and must be entered again after Polhem MD restarts.";
        _save.IsEnabled = true;
    }

    private void ApplyPreset()
    {
        if (_preset.SelectedIndex <= 0)
        {
            return;
        }
        var preset = ModelPreset.All[_preset.SelectedIndex - 1];
        _modelLabel.Text = preset.Name;
        _baseUrl.Text = preset.BaseUrl;
        _modelName.Text = preset.ModelName;
    }

    private void Save()
    {
        var settings = _workspace.Settings;
        var baseUrl = _baseUrl.Text?.Trim() ?? string.Empty;
        var modelName = _modelName.Text?.Trim() ?? string.Empty;
        var label = _modelLabel.Text?.Trim() ?? string.Empty;
        var key = _apiKey.Text?.Trim() ?? string.Empty;
        var hasModel = baseUrl.Length > 0 || modelName.Length > 0 || label.Length > 0 || key.Length > 0;

        if (hasModel)
        {
            if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) || !ModelSettings.IsHttp(uri))
            {
                ShowError("Enter the base URL as a full http or https address, such as https://api.openai.com/v1.");
                return;
            }
            if (modelName.Length == 0)
            {
                ShowError("Enter the name of the model to use.");
                return;
            }
        }

        var model = settings.Models.FirstOrDefault();
        try
        {
            if (hasModel)
            {
                model ??= new ModelSettings();
                model.Name = label.Length > 0 ? label : modelName;
                model.BaseUrl = baseUrl;
                model.ModelName = modelName;
                if (!string.Equals(key, _storedKey, StringComparison.Ordinal))
                {
                    if (key.Length > 0)
                    {
                        _credentials?.Set(model.CredentialAccount, key);
                    }
                    else
                    {
                        _credentials?.Remove(model.CredentialAccount);
                    }
                }
                settings.Models = [model];
            }
            else if (model is not null)
            {
                _credentials?.Remove(model.CredentialAccount);
                settings.Models = [];
            }
        }
        catch (CredentialStoreException ex)
        {
            ShowError(ex.Message);
            return;
        }

        settings.Theme = (ThemePreference)Math.Max(0, _theme.SelectedIndex);
        settings.AutoSave = _autoSave.IsChecked == true;
        _workspace.OnSettingsChanged();
        Close();
    }

    private void ShowError(string message)
    {
        _error.Text = message;
        _error.IsVisible = true;
    }

    private static TextBlock Heading(string text) => new() { Text = text, FontSize = 16, FontWeight = FontWeight.SemiBold };

    private static Grid Form(params (string Label, Control Control)[] rows)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("110,*"), RowSpacing = 8 };
        for (var i = 0; i < rows.Length; i++)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var (label, control) = rows[i];
            if (label.Length > 0)
            {
                var text = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetRow(text, i);
                grid.Children.Add(text);
            }
            Grid.SetRow(control, i);
            Grid.SetColumn(control, 1);
            grid.Children.Add(control);
        }
        return grid;
    }
}
