using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// What a service on the Connections page shows when it is opened: what connecting does, and the ways to connect and
/// disconnect. The page lists each card by its icon, its name and its <see cref="Status"/>.
/// </summary>
internal abstract class ConnectionCard : UserControl
{
    /// <summary>The service's icon, one of <see cref="AppIcons"/>.</summary>
    public abstract Geometry Icon { get; }

    /// <summary>The service's name, which no language translates.</summary>
    public abstract string Title { get; }

    /// <summary>One line on the connection, such as "Connected as @octo", in the interface language.</summary>
    public abstract string Status { get; }

    /// <summary>Raised on the UI thread once <see cref="Status"/> may read differently.</summary>
    public event EventHandler? StatusChanged;

    /// <summary>Brings the card up to date with the connection.</summary>
    public abstract Task ActivateAsync();

    /// <summary>Stops following the connection once the settings window closes.</summary>
    public abstract void Detach();

    protected void OnStatusChanged() => StatusChanged?.Invoke(this, EventArgs.Empty);

    /// <summary>The card's content: what connecting does, a key of <see cref="Strings"/>, above <paramref name="body"/>.</summary>
    protected static StackPanel Body(string hintKey, params Control[] body)
    {
        var content = new StackPanel { Spacing = AppTheme.Space4 };
        content.Children.Add(LocBindings.Bind(AppTheme.Secondary(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap }), TextBlock.TextProperty, hintKey));
        content.Children.AddRange(body);
        return content;
    }

    /// <summary>The check that marks what is set up.</summary>
    protected static IconGlyph Checked()
    {
        var glyph = new IconGlyph(AppIcons.CircleCheck, 16) { VerticalAlignment = VerticalAlignment.Center };
        TextElement.SetForeground(glyph, AppTheme.AccentForeground);
        return glyph;
    }

    /// <summary>A shaded part of the card.</summary>
    protected static Border Section(Control content) => AppTheme.Bind(
        new Border { CornerRadius = AppTheme.MediumRadius, Padding = new Thickness(AppTheme.Space3), Child = content },
        Border.BackgroundProperty,
        AppTheme.PanelBackground);
}
