using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace PolhemMd.Theme;

/// <summary>
/// The spacing, corners and colors the app's own controls use, so every view follows one set of values in light and
/// dark. Colors are theme resources: <see cref="Bind"/> one to a property and it changes with the theme.
/// </summary>
internal static class AppTheme
{
    /// <summary>The steps of spacing between and inside controls.</summary>
    public const double Space1 = 4;

    public const double Space2 = 8;

    public const double Space3 = 12;

    public const double Space4 = 16;

    /// <summary>The corners of buttons, list rows and small surfaces.</summary>
    public static CornerRadius SmallRadius { get; } = new(4);

    /// <summary>The corners of cards and panels.</summary>
    public static CornerRadius MediumRadius { get; } = new(6);

    /// <summary>
    /// The light accent tint behind something chosen: a toggle that is on, the selected file. It reads on light and dark
    /// alike, so it is not a theme resource.
    /// </summary>
    public static SolidColorBrush AccentTint { get; } = new(Color.FromArgb(0x26, 0x0A, 0x84, 0xFF));

    /// <summary>The accent tint while it is pressed.</summary>
    public static SolidColorBrush AccentTintPressed { get; } = new(Color.FromArgb(0x40, 0x0A, 0x84, 0xFF));

    /// <summary>An icon or mark in the accent color, on the tint or on the background.</summary>
    public static SolidColorBrush AccentForeground { get; } = new(Color.FromRgb(0x0A, 0x7A, 0xF0));

    /// <summary>Text that supports the main text: notes, hints, counts and labels.</summary>
    public const string SecondaryText = "PolhemSecondaryTextBrush";

    /// <summary>The lines between panes and around lists.</summary>
    public const string Divider = "PolhemDividerBrush";

    /// <summary>Text that says something went wrong.</summary>
    public const string ErrorText = "PolhemErrorTextBrush";

    /// <summary>The theme resources the keys above name, added to the application's resources at start.</summary>
    public static ResourceDictionary CreateResources() => new()
    {
        ThemeDictionaries =
        {
            [ThemeVariant.Light] = new ResourceDictionary
            {
                [SecondaryText] = Brush(0x9E, 0x00, 0x00, 0x00),
                [Divider] = Brush(0x1F, 0x00, 0x00, 0x00),
                [ErrorText] = Brush(0xFF, 0xC4, 0x2B, 0x1C),
            },
            [ThemeVariant.Dark] = new ResourceDictionary
            {
                [SecondaryText] = Brush(0xC5, 0xFF, 0xFF, 0xFF),
                [Divider] = Brush(0x24, 0xFF, 0xFF, 0xFF),
                [ErrorText] = Brush(0xFF, 0xFF, 0x99, 0xA4),
            },
        },
    };

    /// <summary>Gives a property one of the colors above, following the theme. Returns the control.</summary>
    public static T Bind<T>(T control, AvaloniaProperty property, string key)
        where T : Control
    {
        control.Bind(property, control.GetResourceObservable(key));
        return control;
    }

    /// <summary>Shows a text block in <see cref="SecondaryText"/>. Returns it.</summary>
    public static TextBlock Secondary(TextBlock text) => Bind(text, TextBlock.ForegroundProperty, SecondaryText);

    private static SolidColorBrush Brush(byte a, byte r, byte g, byte b) => new(Color.FromArgb(a, r, g, b));
}
