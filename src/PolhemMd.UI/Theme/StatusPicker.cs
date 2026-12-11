using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace PolhemMd.Theme;

/// <summary>
/// A choice shown as plain text, as a status line shows it, that opens a menu of the choices when clicked. Unlike a
/// combo box it has no box and no arrow.
/// </summary>
/// <remarks>
/// With <see cref="Icons"/> set it shows the icon of the choice instead of its text, and the menu shows both; the owner
/// then puts the words in the tooltip and the accessible name.
/// </remarks>
internal sealed class StatusPicker : Button
{
    private readonly TextBlock _text;
    private readonly IconGlyph _icon;
    private IReadOnlyList<string> _items = [];
    private IReadOnlyList<Geometry>? _icons;
    private int _selectedIndex = -1;

    public StatusPicker()
    {
        _text = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        _icon = new IconGlyph(AppIcons.FileText, 14) { VerticalAlignment = VerticalAlignment.Center };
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

    /// <summary>An icon for each of <see cref="Items"/>, shown in place of the text; null shows the text.</summary>
    public IReadOnlyList<Geometry>? Icons
    {
        get => _icons;
        set
        {
            _icons = value;
            Padding = value is null ? new Thickness(6, 2) : new Thickness(4);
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

    /// <summary>The text of the choice made, or an empty text for none.</summary>
    public string SelectedText => _selectedIndex >= 0 && _selectedIndex < _items.Count ? _items[_selectedIndex] : string.Empty;

    private Geometry? IconOf(int index) => _icons is { } icons && index >= 0 && index < icons.Count ? icons[index] : null;

    private void Show()
    {
        _text.Text = SelectedText;
        if (IconOf(_selectedIndex) is { } icon)
        {
            _icon.Icon = icon;
            Content = _icon;
        }
        else
        {
            Content = _text;
        }
    }

    private void OpenMenu()
    {
        var menu = new MenuFlyout { Placement = PlacementMode.TopEdgeAlignedRight };
        for (var i = 0; i < _items.Count; i++)
        {
            var index = i;
            object header = IconOf(i) is { } icon
                ? new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children = { new IconGlyph(icon, 14) { VerticalAlignment = VerticalAlignment.Center }, new TextBlock { Text = _items[i], VerticalAlignment = VerticalAlignment.Center } },
                }
                : _items[i];
            var item = new MenuItem { Header = header, ToggleType = MenuItemToggleType.Radio, IsChecked = i == _selectedIndex };
            item.Click += (_, _) => SelectedIndex = index;
            menu.Items.Add(item);
        }
        menu.ShowAt(this);
    }
}
