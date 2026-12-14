using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The settings as the desktop layout shows them: the pages of <see cref="SettingsEditor"/> under a bar of page
/// buttons, with Save and Cancel on the pages that keep drafts. A desktop window holds it, or a card over a browser
/// page; it asks its holder to close through <see cref="CloseRequested"/>, and the holder calls <see cref="Detach"/> once
/// it closed.
/// </summary>
internal sealed class SettingsSheet : UserControl
{
    private readonly SettingsEditor _editor;
    private readonly ToggleButton[] _pageButtons;
    private readonly ContentControl _page;
    private readonly Control _footer;
    private readonly TextBlock _error;
    private readonly Button _save;
    private SettingsPage _selectedPage = SettingsPage.General;

    /// <param name="appSession">The app's session.</param>
    /// <param name="platformRows">Rows the front end adds to the General page, such as the default app on the desktop.</param>
    /// <param name="closeButton">
    /// Whether the header has a close button: a card over a page has no title bar to close it from, and not everyone
    /// thinks of Escape. A window has its own.
    /// </param>
    public SettingsSheet(AppSessionBase appSession, IEnumerable<(string Label, Control Control)> platformRows, bool closeButton = false)
    {
        _editor = new SettingsEditor(appSession, platformRows);
        _editor.KeysFailed += (_, error) => ShowError(error);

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
        var headerContent = new Panel { Children = { pageBar } };
        if (closeButton)
        {
            CloseButton = new IconButton(AppIcons.X, nameof(Strings.Action_Close), new KeyGesture(Key.Escape))
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, AppTheme.Space2, 0),
            };
            CloseButton.Click += (_, _) => CloseRequested?.Invoke(this, EventArgs.Empty);
            headerContent.Children.Add(CloseButton);
        }
        var header = AppTheme.Bind(
            AppTheme.Bind(new Border { Child = headerContent, BorderThickness = new Thickness(0, 0, 0, 1) }, Border.BorderBrushProperty, AppTheme.Divider),
            Border.BackgroundProperty,
            AppTheme.PanelBackground);
        _page = new ContentControl { Margin = new Thickness(AppTheme.Space4 * 2, AppTheme.Space4 + AppTheme.Space1, AppTheme.Space4 * 2, AppTheme.Space3) };

        _error = AppTheme.Bind(new TextBlock { TextWrapping = TextWrapping.Wrap, IsVisible = false, Margin = new Thickness(0, 0, 0, AppTheme.Space2) }, TextBlock.ForegroundProperty, AppTheme.ErrorText);
        _save = LocBindings.Bind(new Button { MinWidth = 84, IsDefault = true, HorizontalContentAlignment = HorizontalAlignment.Center, IsEnabled = false }, ContentProperty, nameof(Strings.Action_Save));
        _save.Classes.Add("accent");
        _save.Click += (_, _) => Save();
        var cancel = LocBindings.Bind(new Button { MinWidth = 84, HorizontalContentAlignment = HorizontalAlignment.Center }, ContentProperty, nameof(Strings.Action_Cancel));
        cancel.Click += (_, _) => CloseRequested?.Invoke(this, EventArgs.Empty);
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
        _editor.CanSaveChanged += (_, _) => _save.IsEnabled = _editor.CanSave;
        _editor.LoadKeys();
    }

    /// <summary>Raised when Cancel is pressed, or Save once the settings are saved: the holder closes the sheet.</summary>
    public event EventHandler? CloseRequested;

    /// <summary>Lets go of what the pages listen to; called by the holder once the sheet closed.</summary>
    public void Detach() => _editor.Close();

    /// <summary>The close button in the header, when the sheet has one.</summary>
    internal IconButton? CloseButton { get; }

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

    private void Save()
    {
        if (_editor.Save() is { } failure)
        {
            SelectPage(failure.Page);
            ShowError(failure.Message);
            return;
        }
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    private void ShowError(string message)
    {
        _error.Text = message;
        _error.IsVisible = true;
    }
}
