using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// A row of a single-view page's list, tall enough to tap: an icon, a name with a greyed detail under it, and a chevron
/// when it opens another page.
/// </summary>
internal static class PageRow
{
    /// <summary>The height of a row, which a finger can tap.</summary>
    internal const double Height = 48;

    /// <summary>Makes a row.</summary>
    /// <param name="icon">One of <see cref="AppIcons"/>.</param>
    /// <param name="name">The row's name, which is also its accessible name.</param>
    /// <param name="detail">What tells the row apart, greyed under its name, if anything.</param>
    /// <param name="opensPage">Whether the row opens another page, which a chevron says.</param>
    public static Button Create(Geometry icon, TextBlock name, string? detail, bool opensPage)
    {
        name.VerticalAlignment = VerticalAlignment.Center;
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { name } };
        if (!string.IsNullOrEmpty(detail))
        {
            words.Children.Add(AppTheme.Secondary(new TextBlock { Text = detail, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis }));
        }
        var glyph = AppTheme.Bind(new IconGlyph(icon, 20) { VerticalAlignment = VerticalAlignment.Center }, TextElement.ForegroundProperty, AppTheme.SecondaryText);
        var content = new Grid { ColumnDefinitions = ColumnDefinitions.Parse($"Auto,{AppTheme.Space3},*,Auto") };
        content.Children.Add(glyph);
        Grid.SetColumn(words, 2);
        content.Children.Add(words);
        if (opensPage)
        {
            var chevron = new IconGlyph(AppIcons.ChevronDown, 16) { RenderTransform = new RotateTransform(-90), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(chevron, 3);
            content.Children.Add(chevron);
        }
        var row = new Button
        {
            Content = content,
            MinHeight = Height,
            Padding = new Thickness(AppTheme.Space4, AppTheme.Space1),
            CornerRadius = new CornerRadius(0),
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        row.Bind(AutomationProperties.NameProperty, name.GetObservable(TextBlock.TextProperty));
        return row;
    }

    /// <summary>A heading over a group of rows.</summary>
    public static TextBlock Heading(string key) =>
        LocBindings.Bind(
            AppTheme.Secondary(new TextBlock { FontSize = 12, FontWeight = FontWeight.SemiBold, Margin = new Thickness(AppTheme.Space4, AppTheme.Space3, AppTheme.Space4, AppTheme.Space1) }),
            TextBlock.TextProperty,
            key);
}
