using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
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
/// <remarks>
/// The general settings apply as soon as they change. The models and commands are edited as drafts and kept with Save,
/// because an entry can be incomplete and Save is where what is wrong with it is shown.
/// </remarks>
internal sealed class SettingsWindow : Window
{
    private const int GeneralPage = 0;
    private const int ModelsPage = 1;
    private const int CommandsPage = 2;

    private static readonly string[] s_themes = ["System", "Light", "Dark"];

    private static readonly string[] s_fonts = ["Sans serif", "Serif", "Monospaced"];

    private static readonly double[] s_fontSizes = [12, 13, 14, 15, 16, 17, 18, 20, 22, 24];

    private readonly Workspace _workspace;
    private readonly ComboBox _theme;
    private readonly ComboBox _font;
    private readonly ComboBox _fontSize;
    private readonly CheckBox _autoSave;
    private readonly CheckBox _markAiText;
    private readonly ModelSettingsPage _models;
    private readonly CommandSettingsPage _commands;
    private readonly Control[] _pages;
    private readonly ToggleButton[] _pageButtons;
    private readonly ContentControl _page;
    private readonly Control _footer;
    private readonly TextBlock _error;
    private readonly Button _save;
    private ICredentialStore? _credentials;
    private int _selectedPage = -1;

    public SettingsWindow(Workspace workspace)
    {
        _workspace = workspace;
        Title = "Settings";
        Width = 680;
        Height = 560;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var settings = workspace.Settings;
        _theme = new ComboBox { ItemsSource = s_themes, SelectedIndex = (int)settings.Theme, MinWidth = 160 };
        _font = new ComboBox { ItemsSource = s_fonts, SelectedIndex = (int)settings.EditorFont, MinWidth = 160 };
        _fontSize = new ComboBox
        {
            ItemsSource = s_fontSizes.Select(s => $"{s} pt").ToList(),
            SelectedIndex = Math.Max(0, Array.IndexOf(s_fontSizes, settings.EditorFontSize)),
            MinWidth = 100,
        };
        _font.SelectionChanged += (_, _) => ApplyGeneral();
        _fontSize.SelectionChanged += (_, _) => ApplyGeneral();
        _autoSave = new CheckBox { Content = "Save changes automatically", IsChecked = settings.AutoSave };
        _markAiText = new CheckBox { Content = "Tint text written by AI until you change it", IsChecked = settings.MarkAiText };
        _theme.SelectionChanged += (_, _) => ApplyGeneral();
        _autoSave.IsCheckedChanged += (_, _) => ApplyGeneral();
        _markAiText.IsCheckedChanged += (_, _) => ApplyGeneral();
        _models = new ModelSettingsPage(settings);
        _commands = new CommandSettingsPage(settings, () => _models.Models);
        _models.ModelsChanged += (_, _) => _commands.RefreshModels();

        var general = new StackPanel
        {
            Spacing = AppTheme.Space3,
            Children =
            {
                SettingsLayout.Form(
                    ("Theme", _theme),
                    ("Document font", _font),
                    ("Font size", _fontSize),
                    (string.Empty, _autoSave),
                    (string.Empty, _markAiText)),
                SettingsLayout.Note("These settings apply as soon as you change them."),
            },
        };
        var models = new DockPanel();
        var modelsIntro = SettingsLayout.Note(
            "Optional. Connect any service with an OpenAI-compatible Chat Completions API, such as OpenAI, "
            + "OpenRouter, or a local Ollama or LM Studio server. Requests go straight from this computer to the "
            + "address you enter; Polhem MD has no server of its own and collects nothing.");
        modelsIntro.Margin = new Thickness(0, 0, 0, AppTheme.Space3);
        DockPanel.SetDock(modelsIntro, Dock.Top);
        models.Children.Add(modelsIntro);
        models.Children.Add(_models);
        _pages = [general, models, _commands];

        _pageButtons =
        [
            PageButton(AppIcons.Settings, "General", GeneralPage),
            PageButton(AppIcons.Bot, "Models", ModelsPage),
            PageButton(AppIcons.Command, "Commands", CommandsPage),
        ];
        var pageBar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = AppTheme.Space1,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, AppTheme.Space2),
        };
        pageBar.Children.AddRange(_pageButtons);
        var header = AppTheme.Bind(
            AppTheme.Bind(new Border { Child = pageBar, BorderThickness = new Thickness(0, 0, 0, 1) }, Border.BorderBrushProperty, AppTheme.Divider),
            Border.BackgroundProperty,
            AppTheme.PanelBackground);
        _page = new ContentControl { Margin = new Thickness(AppTheme.Space4 * 2, AppTheme.Space4 + AppTheme.Space1, AppTheme.Space4 * 2, AppTheme.Space3) };

        _error = AppTheme.Bind(new TextBlock { TextWrapping = TextWrapping.Wrap, IsVisible = false, Margin = new Thickness(0, 0, 0, AppTheme.Space2) }, TextBlock.ForegroundProperty, AppTheme.ErrorText);
        _save = new Button { Content = "Save", MinWidth = 84, IsDefault = true, HorizontalContentAlignment = HorizontalAlignment.Center, IsEnabled = false };
        _save.Classes.Add("accent");
        _save.Click += (_, _) => Save();
        var cancel = new Button { Content = "Cancel", MinWidth = 84, IsCancel = true, HorizontalContentAlignment = HorizontalAlignment.Center };
        cancel.Click += (_, _) => Close();
        _footer = new StackPanel
        {
            Margin = new Thickness(AppTheme.Space4 * 2, 0, AppTheme.Space4 * 2, AppTheme.Space4 + AppTheme.Space1),
            Children =
            {
                _error,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = AppTheme.Space2, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, _save } },
            },
        };

        var root = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);
        DockPanel.SetDock(_footer, Dock.Bottom);
        root.Children.Add(_footer);
        root.Children.Add(_page);
        Content = root;
        SelectPage(GeneralPage);

        _ = LoadKeysAsync();
    }

    /// <summary>The page shown: 0 for General, 1 for Models, 2 for Commands.</summary>
    internal int SelectedPage => _selectedPage;

    internal int PageCount => _pages.Length;

    /// <summary>Opens the settings on the models page.</summary>
    public void ShowModels() => SelectPage(ModelsPage);

    /// <summary>Shows a page; Save and Cancel show only on the pages that keep drafts.</summary>
    internal void SelectPage(int index)
    {
        _selectedPage = index;
        _page.Content = _pages[index];
        for (var i = 0; i < _pageButtons.Length; i++)
        {
            _pageButtons[i].IsChecked = i == index;
        }
        _footer.IsVisible = index != GeneralPage;
    }

    private ToggleButton PageButton(Geometry icon, string name, int index)
    {
        var button = new ToggleButton
        {
            Width = 84,
            Height = 52,
            Padding = new Thickness(0),
            CornerRadius = AppTheme.MediumRadius,
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = new StackPanel
            {
                Spacing = 3,
                Children =
                {
                    new IconGlyph(icon, 20) { HorizontalAlignment = HorizontalAlignment.Center },
                    new TextBlock { Text = name, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center },
                },
            },
        };
        // The chosen page gets the light accent tint of the app's other toggles.
        foreach (var state in new[] { string.Empty, "PointerOver", "Pressed" })
        {
            button.Resources["ToggleButtonBackgroundChecked" + state] = state == "Pressed" ? AppTheme.AccentTintPressed : AppTheme.AccentTint;
            button.Resources["ToggleButtonForegroundChecked" + state] = AppTheme.AccentForeground;
            button.Resources["ToggleButtonBorderBrushChecked" + state] = Brushes.Transparent;
        }
        AutomationProperties.SetName(button, name);
        // A click on the chosen page leaves it chosen.
        button.Click += (_, _) => SelectPage(index);
        return button;
    }

    private async Task LoadKeysAsync()
    {
        _credentials = await _workspace.CredentialStore;
        if (_models.LoadKeys(_credentials) is { } error)
        {
            ShowError(error);
        }
        _save.IsEnabled = true;
    }

    private void ApplyGeneral()
    {
        var settings = _workspace.Settings;
        settings.Theme = (ThemePreference)Math.Max(0, _theme.SelectedIndex);
        settings.EditorFont = (EditorFont)Math.Max(0, _font.SelectedIndex);
        settings.EditorFontSize = s_fontSizes[Math.Max(0, _fontSize.SelectedIndex)];
        settings.AutoSave = _autoSave.IsChecked == true;
        settings.MarkAiText = _markAiText.IsChecked == true;
        _workspace.OnSettingsChanged();
    }

    private void Save()
    {
        var settings = _workspace.Settings;
        if (_models.Validate() is { } modelError)
        {
            SelectPage(ModelsPage);
            ShowError(modelError);
            return;
        }
        if (_commands.Validate() is { } commandError)
        {
            SelectPage(CommandsPage);
            ShowError(commandError);
            return;
        }
        try
        {
            _models.Apply(settings, _credentials);
        }
        catch (CredentialStoreException ex)
        {
            SelectPage(ModelsPage);
            ShowError(ex.Message);
            return;
        }
        _commands.Apply(settings);
        _workspace.OnSettingsChanged();
        Close();
    }

    private void ShowError(string message)
    {
        _error.Text = message;
        _error.IsVisible = true;
    }
}
