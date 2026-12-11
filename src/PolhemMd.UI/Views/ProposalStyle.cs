using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>How a proposed change looks in the editor, in the chat's review and in an inline command alike.</summary>
internal static class ProposalStyle
{
    public static SolidColorBrush RemovedBackground { get; } = new(Color.FromArgb(0x30, 0xE5, 0x48, 0x4D));

    public static SolidColorBrush RemovedLine { get; } = new(Color.FromRgb(0xE5, 0x48, 0x4D));

    public static SolidColorBrush AddedBackground { get; } = new(Color.FromArgb(0x30, 0x22, 0xA3, 0x5A));

    /// <summary>The icon of a button that accepts an edit.</summary>
    public static SolidColorBrush AcceptForeground { get; } = new(Color.FromRgb(0x2E, 0xA0, 0x43));

    public static SolidColorBrush AddedBorder { get; } = new(Color.FromArgb(0x90, 0x22, 0xA3, 0x5A));

    /// <summary>The range a command is about to work on.</summary>
    public static SolidColorBrush TargetBackground { get; } = new(Color.FromArgb(0x30, 0x3B, 0x82, 0xF6));

    /// <summary>A card floating over the editor, in the theme's background.</summary>
    public static Border Card(Control child, IBrush border)
    {
        var card = new Border
        {
            Padding = new Thickness(AppTheme.Space2),
            CornerRadius = AppTheme.MediumRadius,
            BorderThickness = new Thickness(1),
            BorderBrush = border,
            BoxShadow = BoxShadows.Parse("0 2 8 0 #30000000"),
            MaxWidth = 560,
            Child = child,
        };
        card.Bind(Border.BackgroundProperty, card.GetResourceObservable("SystemControlBackgroundAltHighBrush"));
        return card;
    }
}
