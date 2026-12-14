using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace PolhemMd.Theme;

/// <summary>
/// The spacing, corners and colors the app's own controls use, so every view follows one set of values in light and
/// dark. Colors are theme resources: <see cref="Bind"/> one to a property and it changes with the theme.
/// </summary>
/// <remarks>
/// The colors are those of VS Code's "Dark (Visual Studio)" and "Light (Visual Studio)" themes, the same ones
/// Polhem's DefineEditor uses, with the light theme's text a step darker (polhem-dev/polhem-md#167):
/// <see cref="CreateFluentTheme"/> gives them to the Fluent theme's controls, and the
/// resources below to the app's own views.
/// </remarks>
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
    public static SolidColorBrush AccentTint { get; } = new(Color.FromArgb(0x33, 0x00, 0x7A, 0xCC));

    /// <summary>The accent tint while it is pressed.</summary>
    public static SolidColorBrush AccentTintPressed { get; } = new(Color.FromArgb(0x55, 0x00, 0x7A, 0xCC));

    /// <summary>An icon or mark in the accent color, on the tint or on the background.</summary>
    public static SolidColorBrush AccentForeground { get; } = new(Color.FromRgb(0x1C, 0x8C, 0xE0));

    /// <summary>The font size of the interface, as VS Code and DefineEditor draw it.</summary>
    public const double FontSize = 13;

    /// <summary>The background of the panes around the document: the sidebar, the toolbar, the status bar and the chat.</summary>
    public const string PanelBackground = "PolhemPanelBackgroundBrush";

    /// <summary>Text that supports the main text: notes, hints, counts and labels.</summary>
    public const string SecondaryText = "PolhemSecondaryTextBrush";

    /// <summary>The lines between panes and around lists.</summary>
    public const string Divider = "PolhemDividerBrush";

    /// <summary>Text that says something went wrong.</summary>
    public const string ErrorText = "PolhemErrorTextBrush";

    /// <summary>
    /// The edge of a dialog shown as a card over the page. The dark card has the editor's background, so without an
    /// edge it runs into the dimmed page behind it.
    /// </summary>
    public const string DialogBorder = "PolhemDialogBorderBrush";

    /// <summary>The theme resources the keys above name, added to the application's resources at start.</summary>
    public static ResourceDictionary CreateResources() => new()
    {
        // The Fluent controls' own text size.
        ["ControlContentThemeFontSize"] = FontSize,
        ThemeDictionaries =
        {
            // sideBar.background, descriptionForeground, panel.border, errorForeground and editorWidget.border of each theme. The light
            // secondary text is darker than VS Code's #717171, which reads faint on white at this size.
            [ThemeVariant.Light] = new ResourceDictionary
            {
                [PanelBackground] = Brush(0xFF, 0xF3, 0xF3, 0xF3),
                [SecondaryText] = Brush(0xFF, 0x55, 0x55, 0x55),
                [Divider] = Brush(0x59, 0x80, 0x80, 0x80),
                [ErrorText] = Brush(0xFF, 0xE5, 0x14, 0x00),
                [DialogBorder] = Brush(0xFF, 0xC8, 0xC8, 0xC8),
            },
            [ThemeVariant.Dark] = new ResourceDictionary
            {
                [PanelBackground] = Brush(0xFF, 0x25, 0x25, 0x26),
                [SecondaryText] = Brush(0xB3, 0xCC, 0xCC, 0xCC),
                [Divider] = Brush(0x59, 0x80, 0x80, 0x80),
                [ErrorText] = Brush(0xFF, 0xF4, 0x87, 0x71),
                [DialogBorder] = Brush(0xFF, 0x45, 0x45, 0x45),
            },
        },
    };

    /// <summary>
    /// The Fluent theme in the Visual Studio colors: the document on editor.background, text in foreground rather than
    /// pure white or black, and the blue accent. A color not set keeps Fluent's.
    /// </summary>
    public static FluentTheme CreateFluentTheme()
    {
        var accent = Color.FromRgb(0x00, 0x7A, 0xCC);
        var editor = Color.FromRgb(0x1E, 0x1E, 0x1E);
        var theme = new FluentTheme();
        theme.Palettes[ThemeVariant.Dark] = new ColorPaletteResources
        {
            Accent = accent,
            RegionColor = editor,
            AltHigh = editor,
            AltMediumHigh = WithAlpha(editor, 0xCC),
            AltMedium = WithAlpha(editor, 0x99),
            AltMediumLow = WithAlpha(editor, 0x66),
            AltLow = WithAlpha(editor, 0x33),
            BaseHigh = Color.FromRgb(0xCC, 0xCC, 0xCC),
            ChromeLow = Color.FromRgb(0x25, 0x25, 0x26),
            ChromeMedium = Color.FromRgb(0x2D, 0x2D, 0x2D),
            ChromeMediumLow = Color.FromRgb(0x33, 0x33, 0x33),
            ChromeDisabledHigh = Color.FromRgb(0x3C, 0x3C, 0x3C),
            ErrorText = Color.FromRgb(0xF4, 0x87, 0x71),
        };
        // NOTE: The light text is darker than VS Code's #3B3B3B. Dark text of normal weight renders thin on white at
        // 13 px, so the copied value reads fainter than the dark theme's text.
        theme.Palettes[ThemeVariant.Light] = new ColorPaletteResources
        {
            Accent = accent,
            BaseHigh = Color.FromRgb(0x1F, 0x1F, 0x1F),
            ErrorText = Color.FromRgb(0xE5, 0x14, 0x00),
        };
        return theme;
    }

    /// <summary>Gives <paramref name="app"/> the app's name, styles and resources, on every front end and in the tests.</summary>
    public static void AddTo(Application app)
    {
        app.Name = "Polhem MD";
        app.Styles.Add(CreateFluentTheme());
        app.Styles.Add(new Polhem.Chat.Avalonia.ChatTheme());
        app.Resources.MergedDictionaries.Add(CreateResources());
        app.Styles.Add(new Style(x => x.Is<Window>())
        {
            Setters =
            {
                new Setter(Avalonia.Controls.Primitives.TemplatedControl.FontSizeProperty, FontSize),
                new Setter(Window.IconProperty, new WindowIcon(AppIcon)),
            },
        });
    }

    /// <summary>The app's icon, as the windows and About show it.</summary>
    public static Avalonia.Media.Imaging.Bitmap AppIcon => s_appIcon.Value;

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Minor Code Smell", "S1075:URIs should not be hardcoded", Justification = "An avares URI names a resource built into this assembly, not a location that varies.")]
    private static readonly Lazy<Avalonia.Media.Imaging.Bitmap> s_appIcon =
        new(() => new Avalonia.Media.Imaging.Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri("avares://PolhemMd.UI/Assets/AppIcon.png"))));

    /// <summary>Gives a property one of the colors above, following the theme. Returns the control.</summary>
    public static T Bind<T>(T control, AvaloniaProperty property, string key)
        where T : Control
    {
        control.Bind(property, control.GetResourceObservable(key));
        return control;
    }

    /// <summary>Shows a text block in <see cref="SecondaryText"/>. Returns it.</summary>
    public static TextBlock Secondary(TextBlock text) => Bind(text, TextBlock.ForegroundProperty, SecondaryText);

    private static Color WithAlpha(Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);

    private static SolidColorBrush Brush(byte a, byte r, byte g, byte b) => new(Color.FromArgb(a, r, g, b));

    /// <summary>
    /// A splitter between panes, wide enough to grab but drawn as a one-pixel line in its middle, as VS Code draws its
    /// sashes; the theme's splitter would paint its whole width.
    /// </summary>
    internal static GridSplitter PaneSplitter()
    {
        const double width = 5;
        var line = Avalonia.Media.Color.FromArgb(0x59, 0x80, 0x80, 0x80);
        var clear = Avalonia.Media.Colors.Transparent;
        var (from, to) = ((width - 1) / 2 / width, (width + 1) / 2 / width);
        return new GridSplitter
        {
            ResizeDirection = GridResizeDirection.Columns,
            Width = width,
            MinWidth = 0,
            Background = new Avalonia.Media.LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
                GradientStops =
                {
                    new Avalonia.Media.GradientStop(clear, from),
                    new Avalonia.Media.GradientStop(line, from),
                    new Avalonia.Media.GradientStop(line, to),
                    new Avalonia.Media.GradientStop(clear, to),
                },
            },
        };
    }
}
