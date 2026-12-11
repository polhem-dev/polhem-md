using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Credentials;
using PolhemMd.Settings;
using PolhemMd.Localization;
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
internal sealed class SettingsWindow : Window, IDialogHost
{


    private static readonly double[] s_fontSizes = [12, 13, 14, 15, 16, 17, 18, 20, 22, 24];

    private readonly AppSession _appSession;
    private readonly StrongBox<bool> _filling = new();
    private readonly ComboBox _language;
    private readonly ComboBox _theme;
    private readonly ComboBox _font;
    private readonly ComboBox _fontSize;
    private readonly CheckBox _autoSave;
    private bool _edited;
    private bool _keysLoaded;
    private readonly Task _keysLoading;
    private readonly CheckBox _markAiText;
    private readonly CheckBox _loadRemoteImages;
    private readonly CheckBox _showFrontMatter;
    private readonly CheckBox _checkForUpdates;
    private readonly SelectableTextBlock _version;
    private readonly ModelSettingsPage _models;
    private readonly CommandSettingsPage _commands;
    private readonly ConnectionSettingsPage _connections;
    private readonly Control[] _pages;
    private readonly ToggleButton[] _pageButtons;
    private readonly ContentControl _page;
    private readonly Control _footer;
    private readonly TextBlock _error;
    private readonly Button _save;
    private ICredentialStore? _credentials;
    private SettingsPage _selectedPage = SettingsPage.General;

    public SettingsWindow(AppSession appSession)
    {
        _appSession = appSession;
        LocBindings.Bind(this, TitleProperty, nameof(Strings.Settings_Title));
        Width = 680;
        Height = 620;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var settings = appSession.Settings;
        _language = new ComboBox { MinWidth = 160 };
        SettingsLayout.Choices(
            _language,
            () => [Loc.T(nameof(Strings.Choice_System)), .. Loc.Languages.Select(l => l.Name)],
            1 + Loc.Languages.ToList().FindIndex(l => string.Equals(l.Culture, settings.Language, StringComparison.OrdinalIgnoreCase)),
            _filling);
        _language.SelectionChanged += (_, _) => ApplyLanguage();
        _theme = new ComboBox { MinWidth = 160 };
        SettingsLayout.Choices(
            _theme,
            () => [Loc.T(nameof(Strings.Choice_System)), Loc.T(nameof(Strings.Theme_Light)), Loc.T(nameof(Strings.Theme_Dark))],
            (int)settings.Theme,
            _filling);
        _font = new ComboBox { MinWidth = 160 };
        SettingsLayout.Choices(
            _font,
            () => [Loc.T(nameof(Strings.Font_Sans)), Loc.T(nameof(Strings.Font_Serif)), Loc.T(nameof(Strings.Font_Mono))],
            (int)settings.EditorFont,
            _filling);
        _fontSize = new ComboBox
        {
            ItemsSource = s_fontSizes.Select(s => $"{s} pt").ToList(),
            SelectedIndex = Math.Max(0, Array.IndexOf(s_fontSizes, settings.EditorFontSize)),
            MinWidth = 100,
        };
        _font.SelectionChanged += (_, _) => ApplyGeneral();
        _fontSize.SelectionChanged += (_, _) => ApplyGeneral();
        _autoSave = LocBindings.Bind(new CheckBox { IsChecked = settings.AutoSave }, ContentProperty, nameof(Strings.Settings_AutoSave));
        _markAiText = LocBindings.Bind(new CheckBox { IsChecked = settings.MarkAiText }, ContentProperty, nameof(Strings.Settings_MarkAiText));
        _loadRemoteImages = LocBindings.Bind(new CheckBox { IsChecked = settings.LoadRemoteImages }, ContentProperty, nameof(Strings.Settings_LoadRemoteImages));
        _loadRemoteImages.IsCheckedChanged += (_, _) => ApplyGeneral();
        _showFrontMatter = LocBindings.Bind(new CheckBox { IsChecked = settings.ShowFrontMatter }, ContentProperty, nameof(Strings.Settings_ShowFrontMatter));
        _showFrontMatter.IsCheckedChanged += (_, _) => ApplyGeneral();
        _checkForUpdates = LocBindings.Bind(new CheckBox { IsChecked = settings.CheckForUpdates }, ContentProperty, nameof(Strings.Settings_CheckForUpdates));
        _checkForUpdates.IsCheckedChanged += (_, _) => ApplyGeneral();
        // Selectable, so the version can be copied into a bug report.
        _version = new SelectableTextBlock { Text = Updates.AppVersion.Text, VerticalAlignment = VerticalAlignment.Center };
        _theme.SelectionChanged += (_, _) => ApplyGeneral();
        _autoSave.IsCheckedChanged += (_, _) => ApplyGeneral();
        _markAiText.IsCheckedChanged += (_, _) => ApplyGeneral();
        _models = new ModelSettingsPage(settings);
        _commands = new CommandSettingsPage(settings, _models.Models);
        _models.ModelsChanged += (_, _) => _commands.RefreshModels();
        _models.Edited += (_, _) => MarkEdited();
        _commands.Edited += (_, _) => MarkEdited();

        var general = new StackPanel
        {
            Spacing = AppTheme.Space3,
            Children =
            {
                SettingsLayout.Form(GeneralRows()),
                SettingsLayout.Note(nameof(Strings.Settings_AppliesAtOnce)),
            },
        };
        var models = new DockPanel();
        var modelsIntro = SettingsLayout.Note(nameof(Strings.Settings_ModelsIntro));
        modelsIntro.Margin = new Thickness(0, 0, 0, AppTheme.Space3);
        DockPanel.SetDock(modelsIntro, Dock.Top);
        models.Children.Add(modelsIntro);
        models.Children.Add(_models);
        _connections = new ConnectionSettingsPage(appSession);
        Closed += (_, _) => _connections.Detach();
        _pages = [general, models, _commands, _connections];

        _pageButtons =
        [
            PageButton(AppIcons.Settings, nameof(Strings.Page_General), SettingsPage.General),
            PageButton(AppIcons.Bot, nameof(Strings.Page_Models), SettingsPage.Models),
            PageButton(AppIcons.Command, nameof(Strings.Page_Commands), SettingsPage.Commands),
            PageButton(AppIcons.Plug, nameof(Strings.Page_Connections), SettingsPage.Connections),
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
        _save = LocBindings.Bind(new Button { MinWidth = 84, IsDefault = true, HorizontalContentAlignment = HorizontalAlignment.Center, IsEnabled = false }, ContentProperty, nameof(Strings.Action_Save));
        _save.Classes.Add("accent");
        _save.Click += (_, _) => Save();
        var cancel = LocBindings.Bind(new Button { MinWidth = 84, HorizontalContentAlignment = HorizontalAlignment.Center }, ContentProperty, nameof(Strings.Action_Cancel));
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
        SelectPage(SettingsPage.General);
        // Escape closes the window on every page, as Cancel does where the footer shows, so the button is not marked
        // IsCancel as well.
        Shortcuts.BindClose(this, escape: true);

        _keysLoading = LoadKeysAsync();
    }

    /// <summary>The page shown.</summary>
    internal SettingsPage SelectedPage => _selectedPage;

    /// <summary>The Connections page.</summary>
    internal ConnectionSettingsPage Connections => _connections;

    internal int PageCount => _pages.Length;

    /// <summary>The version of the running app the General page shows; for tests.</summary>
    internal string? VersionText => _version.Text;

    /// <summary>The check box that turns the daily check for a new version on and off; for tests.</summary>
    internal CheckBox CheckForUpdates => _checkForUpdates;

    /// <summary>Shows a page; Save and Cancel show only on the pages that keep drafts.</summary>
    internal void SelectPage(SettingsPage page)
    {
        _selectedPage = page;
        _page.Content = _pages[(int)page];
        for (var i = 0; i < _pageButtons.Length; i++)
        {
            _pageButtons[i].IsChecked = i == (int)page;
        }
        _footer.IsVisible = page is SettingsPage.Models or SettingsPage.Commands;
        if (page == SettingsPage.Connections)
        {
            _ = _connections.ActivateAsync();
        }
    }

    private ToggleButton PageButton(Geometry icon, string key, SettingsPage index)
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
                    LocBindings.Bind(new TextBlock { FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center }, TextBlock.TextProperty, key),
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
        LocBindings.Bind(button, AutomationProperties.NameProperty, key);
        // A click on the chosen page leaves it chosen.
        button.Click += (_, _) => SelectPage(index);
        return button;
    }

    private async Task LoadKeysAsync()
    {
        _credentials = await _appSession.CredentialStore;
        if (await _models.LoadKeysAsync(_credentials) is { } error)
        {
            ShowError(error);
        }
        _keysLoaded = true;
        _save.IsEnabled = _edited;
    }

    /// <summary>Save turns on once a model or a command changed, and the stored keys are read.</summary>
    private void MarkEdited()
    {
        _edited = true;
        _save.IsEnabled = _keysLoaded;
    }

    /// <summary>Completes once the stored keys are read, which happens off the UI thread; for tests.</summary>
    internal Task KeysLoaded => _keysLoading;

    /// <summary>Whether Save can be pressed; for tests.</summary>
    internal bool CanSave => _save.IsEnabled;

    private void ApplyLanguage()
    {
        if (_filling.Value || _language.SelectedIndex < 0)
        {
            return;
        }
        var language = _language.SelectedIndex == 0 ? null : Loc.Languages[_language.SelectedIndex - 1].Culture;
        _appSession.Settings.Language = language;
        _appSession.SaveSettings();
        Loc.SetCulture(Loc.Resolve(language));
    }

    /// <summary>
    /// The rows of the General page: the default app's only where the app can register itself, and the update check's
    /// only where the app looks for its own updates.
    /// </summary>
    private (string Label, Control Control)[] GeneralRows()
    {
        List<(string Label, Control Control)> rows =
        [
            (nameof(Strings.Settings_Language), _language),
            (nameof(Strings.Settings_Theme), _theme),
            (nameof(Strings.Settings_DocumentFont), _font),
            (nameof(Strings.Settings_FontSize), _fontSize),
            (string.Empty, _autoSave),
            (string.Empty, _markAiText),
            (string.Empty, _loadRemoteImages),
            (string.Empty, _showFrontMatter),
        ];
        if (_appSession.DefaultApp is { } defaultApp)
        {
            rows.Add((nameof(Strings.Settings_DefaultApp), DefaultAppControl(defaultApp)));
        }
        rows.Add((nameof(Strings.Settings_Version), _version));
        if (_appSession.OffersUpdates)
        {
            rows.Add((string.Empty, new StackPanel { Spacing = AppTheme.Space1, Children = { _checkForUpdates, SettingsLayout.Note(nameof(Strings.Settings_CheckForUpdatesNote)) } }));
        }
        return [.. rows];
    }

    /// <summary>
    /// Whether Polhem MD opens Markdown files, with a button to make it so. It is read again whenever the window comes
    /// back to the front, because the user may have changed it in the system's settings or dialog meanwhile.
    /// </summary>
    private StackPanel DefaultAppControl(Associations.IDefaultAppRegistration registration)
    {
        var isDefault = LocBindings.Bind(new TextBlock { VerticalAlignment = VerticalAlignment.Center }, TextBlock.TextProperty, nameof(Strings.Settings_DefaultApp_IsDefault));
        var other = LocBindings.Bind(new TextBlock { VerticalAlignment = VerticalAlignment.Center }, TextBlock.TextProperty, nameof(Strings.Settings_DefaultApp_Other));
        var choose = SettingsLayout.Note(nameof(Strings.Settings_DefaultApp_Choose));
        var confirm = SettingsLayout.Note(nameof(Strings.Settings_DefaultApp_Confirm));
        var failed = SettingsLayout.Note(nameof(Strings.Settings_DefaultApp_Failed));
        choose.IsVisible = confirm.IsVisible = failed.IsVisible = false;
        MakeDefaultButton = LocBindings.Bind(new Button(), ContentProperty, nameof(Strings.Settings_DefaultApp_Make));
        void Show(bool shown)
        {
            IsDefaultApp = isDefault.IsVisible = shown;
            other.IsVisible = MakeDefaultButton.IsVisible = !shown;
            if (shown)
            {
                choose.IsVisible = confirm.IsVisible = failed.IsVisible = false;
            }
        }
        MakeDefaultButton.Click += async (_, _) =>
        {
            var result = registration.MakeDefault();
            Show(result == Associations.DefaultAppResult.Default);
            choose.IsVisible = result == Associations.DefaultAppResult.ChooseInSystemSettings;
            confirm.IsVisible = result == Associations.DefaultAppResult.ConfirmInSystemDialog;
            failed.IsVisible = result == Associations.DefaultAppResult.Failed;
            if (result == Associations.DefaultAppResult.ChooseInSystemSettings && registration.SystemSettingsPage is { } page)
            {
                await Launcher.LaunchUriAsync(page);
            }
        };
        Activated += (_, _) => Show(registration.IsDefault());
        Show(registration.IsDefault());
        return new StackPanel
        {
            Spacing = AppTheme.Space1,
            Children =
            {
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = AppTheme.Space3, Children = { isDefault, other, MakeDefaultButton } },
                choose,
                confirm,
                failed,
            },
        };
    }

    /// <summary>The button that makes Polhem MD the default for Markdown files; for tests.</summary>
    internal Button? MakeDefaultButton { get; private set; }

    /// <summary>Whether the General page shows Polhem MD as the app that opens Markdown files; for tests.</summary>
    internal bool IsDefaultApp { get; private set; }

    private void ApplyGeneral()
    {
        if (_filling.Value)
        {
            return;
        }
        var settings = _appSession.Settings;
        settings.Theme = (ThemePreference)Math.Max(0, _theme.SelectedIndex);
        settings.EditorFont = (EditorFont)Math.Max(0, _font.SelectedIndex);
        settings.EditorFontSize = s_fontSizes[Math.Max(0, _fontSize.SelectedIndex)];
        settings.AutoSave = _autoSave.IsChecked == true;
        settings.MarkAiText = _markAiText.IsChecked == true;
        settings.LoadRemoteImages = _loadRemoteImages.IsChecked == true;
        settings.ShowFrontMatter = _showFrontMatter.IsChecked == true;
        settings.CheckForUpdates = _checkForUpdates.IsChecked == true;
        if (!settings.CheckForUpdates)
        {
            _appSession.DismissUpdate();
        }
        _appSession.OnSettingsChanged();
    }

    private void Save()
    {
        var settings = _appSession.Settings;
        if (_models.Validate() is { } modelError)
        {
            SelectPage(SettingsPage.Models);
            ShowError(modelError);
            return;
        }
        if (_commands.Validate() is { } commandError)
        {
            SelectPage(SettingsPage.Commands);
            ShowError(commandError);
            return;
        }
        try
        {
            _models.Apply(settings, _credentials);
        }
        catch (CredentialStoreException ex)
        {
            SelectPage(SettingsPage.Models);
            ShowError(ex.Message);
            return;
        }
        _commands.Apply(settings);
        _appSession.OnSettingsChanged();
        Close();
    }

    private void ShowError(string message)
    {
        _error.Text = message;
        _error.IsVisible = true;
    }

    /// <inheritdoc/>
    public Task<int> ShowMessageAsync(string title, string message, params string[] buttons) =>
        MessageDialog.ShowAsync(this, title, message, buttons);

    /// <inheritdoc/>
    public Task<(string Message, string Branch)?> ShowGitHubSubmitAsync(GitHub.GitHubFile file, GitHub.GitHubSubmitPlan plan) =>
        GitHubSubmitDialog.ShowAsync(this, file, plan);
}
