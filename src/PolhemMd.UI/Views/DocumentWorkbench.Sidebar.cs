using Avalonia.Controls;

namespace PolhemMd.Views;

/// <summary>The folder sidebar beside the document, which its toggle shows and hides.</summary>
internal sealed partial class DocumentWorkbench
{
    private const double SidebarDefaultWidth = 240;

    /// <summary>The key of the explorer, the panel of the workbench's workspace.</summary>
    internal const string PanelFiles = "files";

    /// <summary>The key of the panel that searches the open folder.</summary>
    internal const string PanelSearch = "search";

    /// <summary>The narrowest the sidebar is remembered at, so it does not come back too narrow to read.</summary>
    private const double SidebarMinWidth = 160;

    private double _sidebarWidth = SidebarDefaultWidth;
    private string _panel = PanelFiles;

    /// <summary>The key of the panel the sidebar shows.</summary>
    internal string Panel => _panel;

    /// <summary>The activity bar; for tests.</summary>
    internal ActivityBar ActivityBar => _activityBar;

    /// <summary>
    /// Shows the panel an activity bar icon was picked for, or hides the sidebar when it already shows that panel, as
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

    /// <summary>Shows a panel in the sidebar, and the sidebar when it was hidden.</summary>
    internal void ShowPanel(string key)
    {
        _panel = key;
        _panelHost.Content = key == PanelSearch ? _searchPanel : _sidebar;
        if (_showSidebar)
        {
            ApplySidebar();
        }
        else
        {
            ToggleSidebar();
        }
    }

    /// <summary>Shows the sidebar beside the document, or hides it; the choice is kept for new windows.</summary>
    public void ToggleSidebar()
    {
        if (_showSidebar)
        {
            RememberSidebarWidth();
        }
        _showSidebar = !_showSidebar;
        // Kept first, as the welcome reads it while the sidebar is laid out.
        _appSession.Settings.ShowSidebar = _showSidebar;
        ApplySidebar();
        _appSession.SaveSettings();
    }

    private void ApplySidebar()
    {
        _body.ColumnDefinitions[0].Width = _showSidebar ? new GridLength(_sidebarWidth) : new GridLength(0);
        _panelHost.IsVisible = _showSidebar;
        _body.Children[1].IsVisible = _showSidebar;
        _sidebarButton.IsChecked = _showSidebar;
        _activityBar.Mark(_showSidebar ? _panel : null);
        foreach (var tab in _tabs)
        {
            tab.UpdateWelcome();
        }
        ViewChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Keeps the width the user dragged the sidebar to, for when it shows again.</summary>
    private void RememberSidebarWidth()
    {
        var width = _body.ColumnDefinitions[0].ActualWidth;
        if (width >= SidebarMinWidth)
        {
            _sidebarWidth = width;
        }
    }
}
