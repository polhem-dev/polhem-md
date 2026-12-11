using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The buttons of the welcome page and the empty explorer that open a workspace from an online service: the service's
/// icon and name under a caption that gives the verb, with the whole action in the tooltip and the accessible name.
/// </summary>
internal static class OnlineSourceButton
{
    /// <summary>Creates the caption that introduces the buttons.</summary>
    public static TextBlock Caption(HorizontalAlignment alignment) =>
        LocBindings.Bind(
            AppTheme.Secondary(new TextBlock { FontSize = 12, HorizontalAlignment = alignment, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap }),
            TextBlock.TextProperty,
            nameof(Strings.Welcome_OpenFrom));

    /// <summary>Creates a button showing <paramref name="icon"/> and the service's name.</summary>
    /// <param name="icon">One of <see cref="AppIcons"/>.</param>
    /// <param name="label">The service's name, as a key of <see cref="Strings"/>.</param>
    /// <param name="action">The whole action, as a key of <see cref="Strings"/>, for the tooltip and screen readers.</param>
    public static Button Create(Geometry icon, string label, string action)
    {
        var button = new Button
        {
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = AppTheme.Space2,
                Children =
                {
                    new IconGlyph(icon, 15) { VerticalAlignment = VerticalAlignment.Center },
                    LocBindings.Bind(new TextBlock { VerticalAlignment = VerticalAlignment.Center }, TextBlock.TextProperty, label),
                },
            },
        };
        LocBindings.Bind(button, ToolTip.TipProperty, action);
        LocBindings.Bind(button, AutomationProperties.NameProperty, action);
        return button;
    }
}
