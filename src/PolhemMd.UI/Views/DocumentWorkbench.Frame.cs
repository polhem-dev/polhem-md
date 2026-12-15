using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Input;
using Avalonia.Layout;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>The workbench's frame: the toolbar along the top and the status bar along the bottom.</summary>
internal sealed partial class DocumentWorkbench
{
    /// <summary>Whether the toolbar shows the dot for unsaved changes.</summary>
    internal bool ShowsEdited => _editedDot.IsVisible;

    /// <summary>What the status bar says at the left, or <see langword="null"/> when nothing needs attention.</summary>
    internal string? StatusText => _status.Text;

    /// <summary>The toolbar's toggles, for tests.</summary>
    internal IEnumerable<Avalonia.Controls.Primitives.ToggleButton> ToolbarToggles => _modeButtons.Values.Append(_sidebarButton).Append(_chatButton);

    /// <summary>The toolbar, which a host on macOS makes its title bar.</summary>
    internal Border Toolbar { get; }

    /// <summary>Room for the window buttons that macOS draws at the left of the title bar.</summary>
    private const double MacWindowButtonsWidth = 78;

    /// <summary>
    /// The toolbar: the sidebar toggle and back and forward at the left, Read and Edit in the middle, Submit for a changed
    /// GitHub file and the chat toggle at the right. On macOS it is the title bar itself, with the document's name after
    /// back and forward and a dot beside it while there are unsaved changes; on Windows and Linux it sits under the
    /// system's title bar, which shows the name, and in a browser under the tab, which does.
    /// </summary>
    /// <summary>The button that exports the document shown, where the app has no menu bar to do it from.</summary>
    internal Button? ExportButton { get; private set; }

    /// <summary>The button whose menu holds what only the menu bar has elsewhere, where the app has no menu bar.</summary>
    internal Button? MoreActionsButton { get; private set; }

    private Border BuildToolbar(bool mac)
    {
        var modes = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        foreach (var button in _modeButtons.Values)
        {
            modes.Children.Add(button);
        }
        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = AppTheme.Space3,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _gitHubSubmit, _chatButton },
        };
        if (!_appSession.HasMenuBar)
        {
            ExportButton = Views.ExportButton.Create(() => ActiveDocument);
            right.Children.Insert(right.Children.IndexOf(_chatButton), ExportButton);
            MoreActionsButton = Views.MoreActionsButton.Create(this, _appSession);
            right.Children.Insert(right.Children.IndexOf(_chatButton), MoreActionsButton);
        }
        var left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _sidebarButton, _backButton, _forwardButton },
        };

        var bar = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto,*"),
            Height = mac ? 38 : 36,
            Margin = new Thickness(mac ? MacWindowButtonsWidth : AppTheme.Space2, 0, AppTheme.Space2, 0),
        };
        bar.Children.Add(left);
        Grid.SetColumn(modes, 1);
        bar.Children.Add(modes);
        Grid.SetColumn(right, 2);
        bar.Children.Add(right);
        if (mac)
        {
            var title = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Margin = new Thickness(AppTheme.Space2, 0, AppTheme.Space2, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Children = { _titleText, _editedDot },
            };
            left.Children.Add(title);

            // Dragging the bar moves the window; its buttons still take clicks.
            WindowDecorationProperties.SetElementRole(bar, WindowDecorationsElementRole.TitleBar);
            foreach (Control button in _modeButtons.Values.Append(_sidebarButton).Append(_chatButton).Append<Control>(_gitHubSubmit).Append(_backButton).Append(_forwardButton))
            {
                WindowDecorationProperties.SetElementRole(button, WindowDecorationsElementRole.User);
            }
        }
        // A background, so the whole bar takes the drag and not only its text.
        bar.Background = Avalonia.Media.Brushes.Transparent;
        return OnPanelBackground(Divider(new Border { Child = bar, BorderThickness = new Thickness(0, 0, 0, 1) }, Border.BorderBrushProperty), Border.BackgroundProperty);
    }

    /// <summary>
    /// The status bar: the folder open as the workspace, or the repository and branch of a GitHub file or workspace, and
    /// what needs attention at the left, the
    /// word and character counts at the right.
    /// </summary>
    private Border BuildStatusBar(Control? footer)
    {
        var statusBar = new DockPanel { Margin = new Thickness(AppTheme.Space3, 2), Height = 20 };
        if (footer is not null)
        {
            DockPanel.SetDock(footer, Dock.Right);
            statusBar.Children.Add(footer);
        }
        DockPanel.SetDock(_counts, Dock.Right);
        statusBar.Children.Add(_counts);
        DockPanel.SetDock(_downloadNote, Dock.Left);
        statusBar.Children.Add(_downloadNote);
        DockPanel.SetDock(_folderPlace, Dock.Left);
        statusBar.Children.Add(_folderPlace);
        DockPanel.SetDock(_gitHubPlace, Dock.Left);
        statusBar.Children.Add(_gitHubPlace);
        DockPanel.SetDock(_gitHubBranch, Dock.Left);
        statusBar.Children.Add(_gitHubBranch);
        DockPanel.SetDock(_webAddress, Dock.Left);
        statusBar.Children.Add(_webAddress);
        statusBar.Children.Add(_status);
        return OnPanelBackground(Divider(new Border { Child = statusBar, BorderThickness = new Thickness(0, 1, 0, 0) }, Border.BorderBrushProperty), Border.BackgroundProperty);
    }

    /// <summary>
    /// The settings button at the bottom of the activity bar, the size of the panels' icons above it.
    /// </summary>
    private IconButton SettingsButton()
    {
        var settings = new IconButton(AppIcons.Settings, nameof(Localization.Strings.Action_Settings), Shortcuts.Command(Key.OemComma))
        {
            Width = ActivityBar.ButtonSize,
            Height = ActivityBar.ButtonSize,
            Margin = new Thickness(0, AppTheme.Space2),
        };
        settings.Content = new IconGlyph(AppIcons.Settings, ActivityBar.GlyphSize);
        settings.Click += (_, _) => _appSession.ShowSettings(_host);
        return settings;
    }

    /// <summary>Gives a pane around the document the panel background of the theme.</summary>
    private static T OnPanelBackground<T>(T control, AvaloniaProperty property)
        where T : Control => AppTheme.Bind(control, property, AppTheme.PanelBackground);

}
