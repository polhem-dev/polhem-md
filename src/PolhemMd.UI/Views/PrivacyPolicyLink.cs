using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using PolhemMd.Localization;

namespace PolhemMd.Views;

/// <summary>
/// The link to the privacy policy, which says what the app keeps and where its requests go: in Settings > General, the
/// About window, the welcome page, and the Google Drive card.
/// </summary>
internal static class PrivacyPolicyLink
{
    /// <summary>A link that opens the privacy policy in the browser, in the interface language it has when clicked.</summary>
    public static HyperlinkButton Create(HorizontalAlignment alignment)
    {
        var link = LocBindings.Bind(
            new HyperlinkButton { Padding = new Thickness(0), FontSize = 12, HorizontalAlignment = alignment },
            ContentControl.ContentProperty,
            nameof(Strings.PrivacyPolicy));
        link.Click += (_, _) => _ = TopLevel.GetTopLevel(link)?.Launcher.LaunchUriAsync(ProjectLinks.PrivacyPolicy(Loc.Language));
        return link;
    }
}
