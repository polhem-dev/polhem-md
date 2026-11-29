using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Input;
using Avalonia.Layout;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>The window's frame: the toolbar along the top and the status bar along the bottom.</summary>
internal sealed partial class DocumentWindow
{
    /// <summary>Whether the toolbar shows the dot for unsaved changes.</summary>
    internal bool ShowsEdited => _editedDot.IsVisible;

    /// <summary>What the status bar says at the left, or <see langword="null"/> when nothing needs attention.</summary>
    internal string? StatusText => _status.Text;

    /// <summary>The toolbar's toggles, for tests.</summary>
    internal IEnumerable<Avalonia.Controls.Primitives.ToggleButton> ToolbarToggles => _viewButtons.Values.Append(_sidebarButton).Append(_chatButton);

    /// <summary>Room for the window buttons that macOS draws at the left of the title bar.</summary>
    private const double MacWindowButtonsWidth = 78;

    /// <summary>
    /// The toolbar: the sidebar toggle at the left, the view modes and the chat toggle at the right. On macOS it is the
    /// title bar itself, with the document's name in the middle and a dot beside it while there are unsaved changes; on
    /// Windows and Linux it sits under the system's title bar, which shows the name.
    /// </summary>
    private Border BuildToolbar()
    {
        var mac = OperatingSystem.IsMacOS();
        var viewModes = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        foreach (var button in _viewButtons.Values)
        {
            viewModes.Children.Add(button);
        }
        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = AppTheme.Space3,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { viewModes, _chatButton },
        };
        _sidebarButton.HorizontalAlignment = HorizontalAlignment.Left;
        _sidebarButton.VerticalAlignment = VerticalAlignment.Center;

        var bar = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto,*"),
            Height = mac ? 38 : 36,
            Margin = new Thickness(mac ? MacWindowButtonsWidth : AppTheme.Space2, 0, AppTheme.Space2, 0),
        };
        bar.Children.Add(_sidebarButton);
        Grid.SetColumn(right, 2);
        bar.Children.Add(right);
        if (mac)
        {
            var title = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { _titleText, _editedDot },
            };
            Grid.SetColumn(title, 1);
            bar.Children.Add(title);

            ExtendClientAreaToDecorationsHint = true;
            ExtendClientAreaTitleBarHeightHint = bar.Height;
            // Dragging the bar moves the window; its buttons still take clicks.
            WindowDecorationProperties.SetElementRole(bar, WindowDecorationsElementRole.TitleBar);
            foreach (var button in _viewButtons.Values.Append(_sidebarButton).Append(_chatButton))
            {
                WindowDecorationProperties.SetElementRole(button, WindowDecorationsElementRole.User);
            }
        }
        // A background, so the whole bar takes the drag and not only its text.
        bar.Background = Avalonia.Media.Brushes.Transparent;
        return OnPanelBackground(Divider(new Border { Child = bar, BorderThickness = new Thickness(0, 0, 0, 1) }, Border.BorderBrushProperty), Border.BackgroundProperty);
    }

    /// <summary>The status bar: what needs attention at the left, the word and character counts at the right.</summary>
    private Border BuildStatusBar()
    {
        var statusBar = new DockPanel { Margin = new Thickness(AppTheme.Space3, 2), Height = 20 };
        DockPanel.SetDock(_counts, Dock.Right);
        statusBar.Children.Add(_counts);
        statusBar.Children.Add(_status);
        return OnPanelBackground(Divider(new Border { Child = statusBar, BorderThickness = new Thickness(0, 1, 0, 0) }, Border.BorderBrushProperty), Border.BackgroundProperty);
    }

    /// <summary>
    /// The sidebar with a settings button under it, for Windows and Linux, where settings have no place in the
    /// application menu as they do on macOS.
    /// </summary>
    private DockPanel WithSettingsButton(Control sidebar)
    {
        var settings = new IconButton(AppIcons.Settings, nameof(Localization.Strings.Action_Settings), Shortcuts.Command(Key.OemComma))
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(AppTheme.Space2, AppTheme.Space1),
        };
        settings.Click += (_, _) => _workspace.ShowSettings(this);
        var column = new DockPanel();
        DockPanel.SetDock(settings, Dock.Bottom);
        column.Children.Add(settings);
        column.Children.Add(sidebar);
        return column;
    }

    /// <summary>Gives a pane around the document the panel background of the theme.</summary>
    private static T OnPanelBackground<T>(T control, AvaloniaProperty property)
        where T : Control => AppTheme.Bind(control, property, AppTheme.PanelBackground);

    /// <summary>
    /// A splitter between panes, wide enough to grab but drawn as a one-pixel line in its middle, as VS Code draws its
    /// sashes; the theme's splitter would paint its whole width.
    /// </summary>
    private static GridSplitter PaneSplitter()
    {
        const double width = 5;
        var line = Avalonia.Media.Color.FromArgb(0x59, 0x80, 0x80, 0x80);
        var clear = Avalonia.Media.Colors.Transparent;
        var (from, to) = ((width - 1) / 2 / width, (width + 1) / 2 / width);
        return new GridSplitter
        {
            ResizeDirection = GridResizeDirection.Columns,
            Width = width,
            MinWidth = 0,
            Background = new Avalonia.Media.LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
                GradientStops =
                {
                    new Avalonia.Media.GradientStop(clear, from),
                    new Avalonia.Media.GradientStop(line, from),
                    new Avalonia.Media.GradientStop(line, to),
                    new Avalonia.Media.GradientStop(clear, to),
                },
            },
        };
    }
}
