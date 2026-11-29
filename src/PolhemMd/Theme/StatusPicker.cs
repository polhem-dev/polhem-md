using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace PolhemMd.Theme;

/// <summary>
/// A choice shown as plain text, as a status line shows it, that opens a menu of the choices when clicked. Unlike a
/// combo box it has no box and no arrow.
/// </summary>
internal sealed class StatusPicker : Button
{
    private readonly TextBlock _text;
    private IReadOnlyList<string> _items = [];
    private int _selectedIndex = -1;

    public StatusPicker()
    {
        _text = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        Content = _text;
        Padding = new Thickness(6, 2);
        MinHeight = 0;
        Background = Brushes.Transparent;
        BorderThickness = new Thickness(0);
        CornerRadius = AppTheme.SmallRadius;
        VerticalAlignment = VerticalAlignment.Center;
        Click += (_, _) => OpenMenu();
    }

    /// <summary>The choices, as the menu lists them.</summary>
    public IReadOnlyList<string> Items
    {
        get => _items;
        set
        {
            _items = value;
            Show();
        }
    }

    /// <summary>The choice made, or -1 for none. Setting it raises <see cref="SelectionChanged"/> when it changes.</summary>
    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            if (_selectedIndex == value)
            {
                return;
            }
            _selectedIndex = value;
            Show();
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler? SelectionChanged;

    protected override Type StyleKeyOverride => typeof(Button);

    private void Show() =>
        _text.Text = _selectedIndex >= 0 && _selectedIndex < _items.Count ? _items[_selectedIndex] : string.Empty;

    private void OpenMenu()
    {
        var menu = new MenuFlyout { Placement = PlacementMode.TopEdgeAlignedRight };
        for (var i = 0; i < _items.Count; i++)
        {
            var index = i;
            var item = new MenuItem { Header = _items[i], ToggleType = MenuItemToggleType.Radio, IsChecked = i == _selectedIndex };
            item.Click += (_, _) => SelectedIndex = index;
            menu.Items.Add(item);
        }
        menu.ShowAt(this);
    }
}
