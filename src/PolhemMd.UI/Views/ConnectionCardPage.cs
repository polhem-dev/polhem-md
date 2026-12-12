using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// A service's card from the Connections page, as a page of its own in the single-view UI, titled with the service's
/// name; the top bar's back button leads to the Connections list.
/// </summary>
internal sealed class ConnectionCardPage : ContentPage
{
    public ConnectionCardPage(ConnectionCard card)
    {
        Card = card;
        Header = MainView.PageTitle(card.Title);
        // The card may still sit on the page shown before, when the user went back and opened it again.
        if (card.Parent is ContentControl previous)
        {
            previous.Content = null;
        }
        Content = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = new ContentControl { Margin = new Thickness(AppTheme.Space4), Content = card },
        };
    }

    /// <summary>The card shown.</summary>
    internal ConnectionCard Card { get; }

    protected override Type StyleKeyOverride => typeof(ContentPage);
}
