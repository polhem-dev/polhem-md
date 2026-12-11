using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The strip of icons along the window's left edge, one for each place documents come from: the files on this computer,
/// GitHub, and any service added later. Picking one shows its panel in the sidebar.
/// </summary>
internal sealed class ActivityBar : UserControl
{
    public const double BarWidth = 44;

    /// <summary>The size of an icon button in the strip.</summary>
    public const double ButtonSize = 36;

    /// <summary>The size of the icon in an icon button of the strip.</summary>
    public const double GlyphSize = 20;

    private readonly StackPanel _items = new() { Spacing = AppTheme.Space1, Margin = new Thickness(0, AppTheme.Space2) };
    private readonly Dictionary<string, IconToggleButton> _buttons = new(StringComparer.Ordinal);

    /// <param name="bottom">What stays at the bottom of the strip, such as the settings button.</param>
    public ActivityBar(Control bottom)
    {
        Width = BarWidth;
        var root = new DockPanel();
        bottom.HorizontalAlignment = HorizontalAlignment.Center;
        DockPanel.SetDock(bottom, Dock.Bottom);
        root.Children.Add(bottom);
        root.Children.Add(_items);
        Content = new Border { BorderThickness = new Thickness(0, 0, 1, 0), Child = root };
        AppTheme.Bind((Border)Content, Border.BorderBrushProperty, AppTheme.Divider);
    }

    /// <summary>An icon was picked; the argument is the key of its panel.</summary>
    public event EventHandler<string>? Picked;

    /// <summary>Adds the icon of a panel.</summary>
    /// <param name="key">The panel's key, given back by <see cref="Picked"/>.</param>
    /// <param name="icon">One of <see cref="AppIcons"/>.</param>
    /// <param name="name">The panel's name, as a key of <see cref="Localization.Strings"/>.</param>
    /// <param name="shortcut">The keys that show the panel, or <see langword="null"/>.</param>
    public void Add(string key, Geometry icon, string name, KeyGesture? shortcut = null)
    {
        var button = new IconToggleButton(icon, name, shortcut) { Width = ButtonSize, Height = ButtonSize, HorizontalAlignment = HorizontalAlignment.Center };
        button.Content = new IconGlyph(icon, GlyphSize);
        button.Click += (_, _) => Picked?.Invoke(this, key);
        _buttons[key] = button;
        _items.Children.Add(button);
    }

    /// <summary>Marks the icon of the panel shown, or none when the sidebar is hidden.</summary>
    public void Mark(string? shown)
    {
        foreach (var (key, button) in _buttons)
        {
            button.IsChecked = key == shown;
        }
    }

    /// <summary>The key of the panel whose icon is marked; for tests.</summary>
    internal string? Marked => _buttons.FirstOrDefault(b => b.Value.IsChecked == true).Key;

    /// <summary>Picks a panel's icon, as a click does; for tests.</summary>
    internal void Pick(string key) => Picked?.Invoke(this, key);
}
