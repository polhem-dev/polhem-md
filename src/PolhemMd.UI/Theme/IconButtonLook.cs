using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Localization;

namespace PolhemMd.Theme;

/// <summary>What <see cref="IconButton"/> and <see cref="IconToggleButton"/> share: size, look, tooltip and name.</summary>
internal static class IconButtonLook
{
    public const double Size = 28;

    public static void Apply(ContentControl button, Geometry icon, string name, KeyGesture? shortcut)
    {
        ApplyLook(button, icon);
        // The name follows the interface language, in the tooltip and for screen readers alike.
        LocBindings.Bind(button, ToolTip.TipProperty, () => Tooltip(Loc.T(name), shortcut));
        LocBindings.Bind(button, AutomationProperties.NameProperty, () => Loc.T(name));
    }

    /// <summary>
    /// Gives <paramref name="button"/> the size and look of an icon button, for a button the app does not create, whose
    /// name is set elsewhere.
    /// </summary>
    public static void ApplyLook(ContentControl button, Geometry icon)
    {
        button.Content = new IconGlyph(icon);
        button.Width = Size;
        button.Height = Size;
        button.Padding = new Thickness(0);
        button.CornerRadius = AppTheme.SmallRadius;
        button.BorderThickness = new Thickness(0);
        // Transparent until the theme's hover and pressed states give it a background.
        button.Background = Brushes.Transparent;
        // The theme fills a disabled button with gray; an icon button stays without a fill and only dims its icon.
        button.Resources["ButtonBackgroundDisabled"] = Brushes.Transparent;
        button.Resources["ButtonBorderBrushDisabled"] = Brushes.Transparent;
        button.Resources["ToggleButtonBackgroundDisabled"] = Brushes.Transparent;
        button.Resources["ToggleButtonBorderBrushDisabled"] = Brushes.Transparent;
        button.HorizontalContentAlignment = HorizontalAlignment.Center;
        button.VerticalContentAlignment = VerticalAlignment.Center;
    }

    /// <summary>The tooltip of an icon button: its name, and its keys when it has some.</summary>
    public static string Tooltip(string name, KeyGesture? shortcut) =>
        shortcut is null ? name : $"{name} ({Views.Shortcuts.Display(shortcut)})";
}
