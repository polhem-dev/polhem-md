using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The desktop's settings window: the pages of <see cref="SettingsEditor"/> under a bar of page buttons, with Save and
/// Cancel on the pages that keep drafts.
/// </summary>
internal sealed class SettingsWindow : Window, IDialogHost
{
    private readonly SettingsEditor _editor;
    private readonly ToggleButton[] _pageButtons;
    private readonly ContentControl _page;
    private readonly Control _footer;
    private readonly TextBlock _error;
    private readonly Button _save;
    private SettingsPage _selectedPage = SettingsPage.General;

    public SettingsWindow(AppSession appSession)
    {
        LocBindings.Bind(this, TitleProperty, nameof(Strings.Settings_Title));
        Width = 680;
        Height = 620;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        List<(string Label, Control Control)> platformRows = [];
        if (appSession.DefaultApp is { } defaultApp)
        {
            platformRows.Add((nameof(Strings.Settings_DefaultApp), DefaultAppControl(defaultApp)));
        }
        _editor = new SettingsEditor(appSession, platformRows);
        _editor.KeysFailed += (_, error) => ShowError(error);
        Closed += (_, _) => _editor.Close();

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
        _editor.CanSaveChanged += (_, _) => _save.IsEnabled = _editor.CanSave;
        _editor.LoadKeys();
    }

    /// <summary>The page shown.</summary>
    internal SettingsPage SelectedPage => _selectedPage;

    /// <summary>The Connections page.</summary>
    internal ConnectionSettingsPage Connections => _editor.Connections;

    internal int PageCount => _pageButtons.Length;

    /// <summary>The version of the running app the General page shows; for tests.</summary>
    internal string? VersionText => _editor.Version.Text;

    /// <summary>The check box that turns the daily check for a new version on and off; for tests.</summary>
    internal CheckBox CheckForUpdates => _editor.CheckForUpdates;

    /// <summary>Completes once the stored keys are read, which happens off the UI thread; for tests.</summary>
    internal Task KeysLoaded => _editor.KeysLoaded;

    /// <summary>Whether Save can be pressed; for tests.</summary>
    internal bool CanSave => _save.IsEnabled;

    /// <summary>Shows a page; Save and Cancel show only on the pages that keep drafts.</summary>
    internal void SelectPage(SettingsPage page)
    {
        _selectedPage = page;
        _page.Content = _editor.Page(page);
        for (var i = 0; i < _pageButtons.Length; i++)
        {
            _pageButtons[i].IsChecked = i == (int)page;
        }
        _footer.IsVisible = page is SettingsPage.Models or SettingsPage.Commands;
        _editor.OnShown(page);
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

    private void Save()
    {
        if (_editor.Save() is { } failure)
        {
            SelectPage(failure.Page);
            ShowError(failure.Message);
            return;
        }
        Close();
    }

    private void ShowError(string message)
    {
        _error.Text = message;
        _error.IsVisible = true;
    }

    /// <inheritdoc/>
    public Task<TResult> ShowAsync<TResult>(DialogForm<TResult> form) => DialogWindow.ShowAsync(this, form);
}
