using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace PolhemMd.Views;

/// <summary>
/// The folder sidebar, pinned beside the document or floating over it. While it is not pinned, pointing at the sidebar
/// toggle or the window's left edge shows it floating, and it hides again once the pointer moves away; the toggle pins
/// and unpins it.
/// </summary>
internal sealed partial class DocumentWindow
{
    private const double SidebarDefaultWidth = 240;

    /// <summary>The key of the panel of the files on this computer.</summary>
    internal const string PanelFiles = "files";

    /// <summary>The key of the panel that searches the open folder.</summary>
    internal const string PanelSearch = "search";

    /// <summary>The key of the GitHub panel.</summary>
    internal const string PanelGitHub = "github";

    /// <summary>The narrowest a pinned sidebar is remembered at, so a floating one is never too narrow to read.</summary>
    private const double SidebarMinWidth = 160;

    /// <summary>How long the pointer may be away from a floating sidebar before it hides, so a path across the toolbar keeps it.</summary>
    private static readonly TimeSpan s_floatingCloseDelay = TimeSpan.FromMilliseconds(300);

    private static readonly BoxShadows s_floatingShadow = BoxShadows.Parse("4 0 16 0 #40000000");

    /// <summary>Holds the sidebar in its column while pinned, and over the document while floating.</summary>
    private readonly Border _sidebarHost = new();

    /// <summary>A strip along the window's left edge that shows the sidebar floating while it is not pinned.</summary>
    private readonly Border _sidebarEdge = new() { Width = 6, HorizontalAlignment = HorizontalAlignment.Left, Background = Brushes.Transparent };

    private DispatcherTimer? _floatingClose;
    private double _sidebarWidth = SidebarDefaultWidth;
    private bool _sidebarFloating;
    private string _panel = PanelFiles;

    /// <summary>Set when the toggle unpins the sidebar, so it does not float again under the pointer until the pointer leaves the toggle.</summary>
    private bool _holdFloating;

    /// <summary>The key of the panel the sidebar shows.</summary>
    internal string Panel => _panel;

    /// <summary>The GitHub panel; for tests.</summary>
    internal GitHubPanel GitHubPanel => _gitHubPanel;

    /// <summary>The activity bar; for tests.</summary>
    internal ActivityBar ActivityBar => _activityBar;

    /// <summary>
    /// Shows the panel an activity bar icon was picked for, or hides the sidebar when that panel is the one pinned, as
    /// VS Code does.
    /// </summary>
    private void PickPanel(string key)
    {
        if (key == _panel && _showSidebar)
        {
            ToggleSidebar();
            return;
        }
        ShowPanel(key);
    }

    /// <summary>Shows a panel in the sidebar, pinning the sidebar when it was hidden.</summary>
    internal void ShowPanel(string key)
    {
        _panel = key;
        _panelHost.Content = key switch
        {
            PanelGitHub => _gitHubPanel,
            PanelSearch => _searchPanel,
            _ => _sidebar,
        };
        if (key == PanelGitHub)
        {
            _ = _gitHubPanel.ActivateAsync();
        }
        if (_showSidebar)
        {
            ApplySidebar();
        }
        else
        {
            ToggleSidebar();
        }
    }

    /// <summary>Whether the sidebar is floating over the document, shown while not pinned.</summary>
    internal bool SidebarFloats => _sidebarFloating;

    /// <summary>Puts the sidebar in the body, with what shows it floating; called once the body and the toggle exist.</summary>
    private void SetUpSidebar(Control sidebar)
    {
        OnPanelBackground(_sidebarHost, Border.BackgroundProperty);
        Divider(_sidebarHost, Border.BorderBrushProperty);
        _sidebarHost.Child = sidebar;
        _sidebarHost.ZIndex = 2;
        _sidebarEdge.ZIndex = 1;
        Grid.SetColumnSpan(_sidebarEdge, 3);
        _body.Children.Add(_sidebarEdge);

        _sidebarEdge.PointerEntered += (_, _) => ShowFloatingSidebar();
        _sidebarButton.PointerEntered += (_, _) =>
        {
            if (!_holdFloating)
            {
                ShowFloatingSidebar();
            }
        };
        _sidebarButton.PointerExited += (_, _) => _holdFloating = false;
        AddHandler(PointerMovedEvent, OnPointerMovedForSidebar, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(KeyDownEvent, OnKeyDownForSidebar, RoutingStrategies.Tunnel);
    }

    /// <summary>Pins the sidebar beside the document, or unpins and hides it; the choice is kept for new windows.</summary>
    public void ToggleSidebar()
    {
        var pin = !_showSidebar;
        if (!pin)
        {
            RememberSidebarWidth();
            // The pointer is usually still on the toggle that was just clicked; the sidebar stays hidden until it leaves.
            _holdFloating = _sidebarButton.IsPointerOver;
        }
        _showSidebar = pin;
        ApplySidebar();
        _appSession.Settings.ShowSidebar = _showSidebar;
        _appSession.SaveSettings();
    }

    private void ApplySidebar()
    {
        var pinned = _showSidebar;
        if (pinned)
        {
            _sidebarFloating = false;
            _floatingClose?.Stop();
        }
        var shown = pinned || _sidebarFloating;
        _body.ColumnDefinitions[0].Width = pinned ? new GridLength(_sidebarWidth) : new GridLength(0);
        Grid.SetColumnSpan(_sidebarHost, pinned ? 1 : 3);
        _sidebarHost.HorizontalAlignment = pinned ? HorizontalAlignment.Stretch : HorizontalAlignment.Left;
        _sidebarHost.Width = pinned ? double.NaN : _sidebarWidth;
        _sidebarHost.BorderThickness = pinned ? default : new Thickness(0, 0, 1, 0);
        _sidebarHost.BoxShadow = pinned ? default : s_floatingShadow;
        _sidebarHost.IsVisible = shown;
        _body.Children[1].IsVisible = pinned;
        _sidebarEdge.IsVisible = !shown;
        _sidebarButton.IsChecked = pinned;
        _activityBar.Mark(shown ? _panel : null);
        ViewChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ShowFloatingSidebar()
    {
        _floatingClose?.Stop();
        if (_showSidebar || _sidebarFloating)
        {
            return;
        }
        _sidebarFloating = true;
        ApplySidebar();
    }

    private void HideFloatingSidebar()
    {
        _floatingClose?.Stop();
        if (!_sidebarFloating)
        {
            return;
        }
        _sidebarFloating = false;
        ApplySidebar();
    }

    /// <summary>Keeps the width the user dragged the pinned sidebar to, for the floating one and the next pin.</summary>
    private void RememberSidebarWidth()
    {
        var width = _body.ColumnDefinitions[0].ActualWidth;
        if (width >= SidebarMinWidth)
        {
            _sidebarWidth = width;
        }
    }

    /// <summary>
    /// Hides a floating sidebar a moment after the pointer moves off it and off the toggle. The window's own pointer
    /// moves are watched, not the sidebar's exits, so a context menu opened from the sidebar does not hide it.
    /// </summary>
    private void OnPointerMovedForSidebar(object? sender, PointerEventArgs e)
    {
        if (!_sidebarFloating)
        {
            return;
        }
        if (IsPointerOn(_sidebarHost, e) || IsPointerOn(_sidebarButton, e))
        {
            _floatingClose?.Stop();
            return;
        }
        _floatingClose ??= CreateFloatingCloseTimer();
        if (!_floatingClose.IsEnabled)
        {
            _floatingClose.Start();
        }
    }

    private DispatcherTimer CreateFloatingCloseTimer()
    {
        var timer = new DispatcherTimer { Interval = s_floatingCloseDelay };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            // A name being typed for a new file keeps the sidebar until the typing is done.
            if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is TextBox box && box.GetVisualAncestors().Contains(_sidebarHost))
            {
                return;
            }
            HideFloatingSidebar();
        };
        return timer;
    }

    private void OnKeyDownForSidebar(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _sidebarFloating)
        {
            HideFloatingSidebar();
            e.Handled = true;
        }
    }

    private static bool IsPointerOn(Control control, PointerEventArgs e) =>
        control.IsVisible && new Rect(control.Bounds.Size).Contains(e.GetPosition(control));
}
