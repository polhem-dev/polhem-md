using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using PolhemMd.AI;
using PolhemMd.Credentials;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The settings and how they are kept, apart from where they show: the pages of the desktop's settings window, or the
/// single-view UI's settings pages. The models are optional; without one the app is a plain editor.
/// </summary>
/// <remarks>
/// The general settings apply as soon as they change. The models and commands are edited as drafts and kept with
/// <see cref="Save"/>, because an entry can be incomplete and Save is where what is wrong with it is shown.
/// </remarks>
internal sealed class SettingsEditor
{
    private static readonly double[] s_fontSizes = [12, 13, 14, 15, 16, 17, 18, 20, 22, 24];

    private readonly AppSessionBase _appSession;
    private readonly StrongBox<bool> _filling = new();
    private readonly ComboBox _language;
    private readonly ComboBox _theme;
    private readonly ComboBox _font;
    private readonly ComboBox _fontSize;
    private readonly ComboBox _readingWidth;
    private readonly CheckBox _autoSave;
    private readonly CheckBox _markAiText;
    private readonly CheckBox _loadRemoteImages;
    private readonly TrustedImageSitesEditor _trustedImageSites;
    private readonly CheckBox _showFrontMatter;
    private readonly ModelSettingsPage _models;
    private readonly CommandSettingsPage _commands;
    private readonly Control[] _pages;
    private bool _edited;
    private bool _keysLoaded;
    private ICredentialStore? _credentials;

    /// <param name="appSession">The session whose settings are changed.</param>
    /// <param name="platformRows">
    /// Rows of the General page that only the front end knows about, such as the default app on the desktop; they show
    /// before the version.
    /// </param>
    /// <param name="openConnection">
    /// Shows a service's card of the Connections page as a page of its own, in the single-view UI; see
    /// <see cref="ConnectionSettingsPage"/>.
    /// </param>
    public SettingsEditor(AppSessionBase appSession, IEnumerable<(string Label, Control Control)> platformRows, Func<ConnectionCard, Task>? openConnection = null)
    {
        _appSession = appSession;
        var settings = appSession.Settings;
        _language = new ComboBox { MinWidth = 160 };
        SettingsLayout.Choices(
            _language,
            () => [Loc.T(nameof(Strings.Choice_System)), .. Loc.Languages.Select(l => l.Name)],
            1 + Loc.Languages.ToList().FindIndex(l => string.Equals(l.Culture, settings.Language, StringComparison.OrdinalIgnoreCase)),
            _filling);
        _language.SelectionChanged += (_, _) => _ = ApplyLanguageAsync();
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
        _readingWidth = new ComboBox { MinWidth = 160 };
        SettingsLayout.Choices(
            _readingWidth,
            () => [Loc.T(nameof(Strings.ReadingWidth_Standard)), Loc.T(nameof(Strings.ReadingWidth_Wide)), Loc.T(nameof(Strings.ReadingWidth_Full))],
            (int)settings.ReadingWidth,
            _filling);
        _font.SelectionChanged += (_, _) => ApplyGeneral();
        _readingWidth.SelectionChanged += (_, _) => ApplyGeneral();
        _fontSize.SelectionChanged += (_, _) => ApplyGeneral();
        _theme.SelectionChanged += (_, _) => ApplyGeneral();
        _autoSave = CheckBox(settings.AutoSave, nameof(Strings.Settings_AutoSave));
        _markAiText = CheckBox(settings.MarkAiText, nameof(Strings.Settings_MarkAiText));
        _loadRemoteImages = CheckBox(settings.LoadRemoteImages, nameof(Strings.Settings_LoadRemoteImages));
        // Every site's images load while the check box is on, so the list of trusted sites is of no use then.
        _trustedImageSites = new TrustedImageSitesEditor(settings, appSession.OnSettingsChanged) { IsEnabled = !settings.LoadRemoteImages };
        _loadRemoteImages.IsCheckedChanged += (_, _) => _trustedImageSites.IsEnabled = _loadRemoteImages.IsChecked != true;
        _showFrontMatter = CheckBox(settings.ShowFrontMatter, nameof(Strings.Settings_ShowFrontMatter));
        CheckForUpdates = CheckBox(settings.CheckForUpdates, nameof(Strings.Settings_CheckForUpdates));
        // Selectable, so the version can be copied into a bug report.
        Version = new SelectableTextBlock { Text = Updates.AppVersion.Text, VerticalAlignment = VerticalAlignment.Center };
        PrivacyPolicy = PrivacyPolicyLink.Create(HorizontalAlignment.Left);

        _models = new ModelSettingsPage(settings, appSession.PageOrigin);
        _commands = new CommandSettingsPage(settings, _models.Models);
        _models.ModelsChanged += (_, _) => _commands.RefreshModels();
        _models.Edited += (_, _) => MarkEdited();
        _commands.Edited += (_, _) => MarkEdited();

        var general = SettingsLayout.Form(GeneralRows(platformRows));
        var models = new DockPanel();
        var modelsIntro = SettingsLayout.Note(AppleModelSupport.SupportedHere ? nameof(Strings.Settings_ModelsIntro_Apple) : nameof(Strings.Settings_ModelsIntro));
        modelsIntro.Margin = new Thickness(0, 0, 0, AppTheme.Space3);
        DockPanel.SetDock(modelsIntro, Dock.Top);
        models.Children.Add(modelsIntro);
        models.Children.Add(_models);
        Connections = new ConnectionSettingsPage(appSession, openConnection);
        _pages = [general, models, _commands, Connections];
    }

    /// <summary>Raised when <see cref="CanSave"/> changes.</summary>
    public event EventHandler? CanSaveChanged;

    /// <summary>Raised with what went wrong when the stored keys cannot be read.</summary>
    public event EventHandler<string>? KeysFailed;

    /// <summary>The Connections page.</summary>
    public ConnectionSettingsPage Connections { get; }

    /// <summary>The check box that turns the daily check for a new version on and off.</summary>
    public CheckBox CheckForUpdates { get; }

    /// <summary>The version of the running app the General page shows.</summary>
    public SelectableTextBlock Version { get; }

    /// <summary>The link to the privacy policy under the version.</summary>
    internal HyperlinkButton PrivacyPolicy { get; }

    /// <summary>The sites trusted to load images from, under the check box that loads every site's.</summary>
    internal TrustedImageSitesEditor TrustedImageSites => _trustedImageSites;

    /// <summary>Completes once the stored keys are read; see <see cref="LoadKeys"/>.</summary>
    public Task KeysLoaded { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Starts reading the stored keys of the models, which happens off the UI thread. The host calls it once it listens
    /// to <see cref="KeysFailed"/> and <see cref="CanSaveChanged"/>, since the keys can be read before it returns.
    /// </summary>
    public void LoadKeys() => KeysLoaded = LoadKeysAsync();

    /// <summary>Whether there is something to save: a model or a command changed, and the stored keys are read.</summary>
    public bool CanSave => _edited && _keysLoaded;

    /// <summary>The content of a page.</summary>
    public Control Page(SettingsPage page) => _pages[(int)page];

    /// <summary>Called when a page is shown; the Connections page reads the accounts then.</summary>
    public void OnShown(SettingsPage page)
    {
        if (page == SettingsPage.Connections)
        {
            _ = Connections.ActivateAsync();
        }
    }

    /// <summary>Lets go of the session's events, once the settings are no longer shown.</summary>
    public void Close() => Connections.Detach();

    /// <summary>
    /// Keeps the models and commands. Returns <see langword="null"/> when they are kept, or the page and what is wrong
    /// when one of them is not complete or a key cannot be stored.
    /// </summary>
    public (SettingsPage Page, string Message)? Save()
    {
        var settings = _appSession.Settings;
        if (_models.Validate() is { } modelError)
        {
            return (SettingsPage.Models, modelError);
        }
        if (_commands.Validate() is { } commandError)
        {
            return (SettingsPage.Commands, commandError);
        }
        try
        {
            _models.Apply(settings, _credentials);
        }
        catch (CredentialStoreException ex)
        {
            return (SettingsPage.Models, ex.Message);
        }
        _commands.Apply(settings);
        _appSession.OnSettingsChanged();
        _edited = false;
        CanSaveChanged?.Invoke(this, EventArgs.Empty);
        return null;
    }

    private static CheckBox CheckBox(bool isChecked, string key) =>
        LocBindings.Bind(new CheckBox { IsChecked = isChecked }, ContentControl.ContentProperty, key);

    /// <summary>
    /// The rows of the General page: the front end's own before the version, the update check's only where the app looks
    /// for its own updates, and the privacy policy last. The privacy policy says what the update check sends, so the check
    /// needs no note of its own.
    /// </summary>
    private (string Label, Control Control)[] GeneralRows(IEnumerable<(string Label, Control Control)> platformRows)
    {
        foreach (var box in new ToggleButton[] { _autoSave, _markAiText, _loadRemoteImages, _showFrontMatter, CheckForUpdates })
        {
            box.IsCheckedChanged += (_, _) => ApplyGeneral();
        }
        List<(string Label, Control Control)> rows =
        [
            (nameof(Strings.Settings_Language), _language),
            (nameof(Strings.Settings_Theme), _theme),
            (nameof(Strings.Settings_DocumentFont), _font),
            (nameof(Strings.Settings_FontSize), _fontSize),
            (nameof(Strings.Settings_ReadingWidth), _readingWidth),
            (string.Empty, new StackPanel { Children = { _autoSave, _markAiText, _loadRemoteImages, _trustedImageSites, _showFrontMatter } }),
            .. platformRows,
            (nameof(Strings.Settings_Version), Version),
        ];
        if (_appSession.OffersUpdates)
        {
            rows.Add((string.Empty, CheckForUpdates));
        }
        rows.Add((string.Empty, PrivacyPolicy));
        return [.. rows];
    }

    private async Task LoadKeysAsync()
    {
        _credentials = await _appSession.CredentialStore;
        if (await _models.LoadKeysAsync(_credentials) is { } error)
        {
            KeysFailed?.Invoke(this, error);
        }
        _keysLoaded = true;
        CanSaveChanged?.Invoke(this, EventArgs.Empty);
    }

    private void MarkEdited()
    {
        _edited = true;
        CanSaveChanged?.Invoke(this, EventArgs.Empty);
    }

    private async Task ApplyLanguageAsync()
    {
        if (_filling.Value || _language.SelectedIndex < 0)
        {
            return;
        }
        var index = _language.SelectedIndex;
        var language = index == 0 ? null : Loc.Languages[index - 1].Culture;
        _appSession.Settings.Language = language;
        _appSession.SaveSettings();
        var culture = Loc.Resolve(language);
        await _appSession.PrepareLanguageAsync(culture);
        // Another language picked while this one got ready wins.
        if (_language.SelectedIndex == index)
        {
            Loc.SetCulture(culture);
        }
    }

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
        settings.ReadingWidth = (ReadingWidth)Math.Max(0, _readingWidth.SelectedIndex);
        settings.AutoSave = _autoSave.IsChecked == true;
        settings.MarkAiText = _markAiText.IsChecked == true;
        settings.LoadRemoteImages = _loadRemoteImages.IsChecked == true;
        settings.ShowFrontMatter = _showFrontMatter.IsChecked == true;
        settings.CheckForUpdates = CheckForUpdates.IsChecked == true;
        if (!settings.CheckForUpdates)
        {
            _appSession.DismissUpdate();
        }
        _appSession.OnSettingsChanged();
    }
}
