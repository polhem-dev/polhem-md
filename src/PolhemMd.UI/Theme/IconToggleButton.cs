using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;

namespace PolhemMd.Theme;

/// <summary>A toggle that shows an icon instead of words, in the accent color while it is on.</summary>
internal sealed class IconToggleButton : ToggleButton
{
    /// <param name="icon">One of <see cref="AppIcons"/>.</param>
    /// <param name="name">What the toggle shows or hides, as a key of <see cref="Localization.Strings"/>, shown in its tooltip and read out by screen readers; a text that is no key shows as it is.</param>
    /// <param name="shortcut">The keys that do the same, shown in the tooltip.</param>
    public IconToggleButton(Geometry icon, string name, KeyGesture? shortcut = null)
    {
        IconButtonLook.Apply(this, icon, name, shortcut);
        // While on, a light accent tint behind an accent icon, instead of the theme's solid accent fill.
        foreach (var state in new[] { string.Empty, "PointerOver", "Pressed" })
        {
            Resources["ToggleButtonBackgroundChecked" + state] = state == "Pressed" ? AppTheme.AccentTintPressed : AppTheme.AccentTint;
            Resources["ToggleButtonForegroundChecked" + state] = AppTheme.AccentForeground;
            Resources["ToggleButtonBorderBrushChecked" + state] = Brushes.Transparent;
        }
    }

    protected override Type StyleKeyOverride => typeof(ToggleButton);
}
