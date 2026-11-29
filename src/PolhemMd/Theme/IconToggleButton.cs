using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;

namespace PolhemMd.Theme;

/// <summary>A toggle that shows an icon instead of words, in the accent color while it is on.</summary>
internal sealed class IconToggleButton : ToggleButton
{
    private static readonly SolidColorBrush s_checkedBackground = new(Color.FromArgb(0x26, 0x0A, 0x84, 0xFF));
    private static readonly SolidColorBrush s_checkedPressed = new(Color.FromArgb(0x40, 0x0A, 0x84, 0xFF));
    private static readonly SolidColorBrush s_checkedForeground = new(Color.FromRgb(0x0A, 0x7A, 0xF0));

    /// <param name="icon">One of <see cref="AppIcons"/>.</param>
    /// <param name="name">What the toggle shows or hides, shown in its tooltip and read out by screen readers.</param>
    /// <param name="shortcut">The keys that do the same, shown in the tooltip.</param>
    public IconToggleButton(Geometry icon, string name, KeyGesture? shortcut = null)
    {
        IconButtonLook.Apply(this, icon, name, shortcut);
        // While on, a light accent tint behind an accent icon, instead of the theme's solid accent fill.
        foreach (var state in new[] { string.Empty, "PointerOver", "Pressed" })
        {
            Resources["ToggleButtonBackgroundChecked" + state] = state == "Pressed" ? s_checkedPressed : s_checkedBackground;
            Resources["ToggleButtonForegroundChecked" + state] = s_checkedForeground;
            Resources["ToggleButtonBorderBrushChecked" + state] = Brushes.Transparent;
        }
    }

    protected override Type StyleKeyOverride => typeof(ToggleButton);
}
