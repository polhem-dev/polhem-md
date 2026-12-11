using Avalonia.Controls;
using Avalonia.Layout;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>The single-view UI's first page: what to open, with Settings at the top.</summary>
internal sealed class HomePage : ContentPage
{
    public HomePage(MainView main)
    {
        Header = MainView.PageTitle("Polhem MD");
        SettingsButton = new IconButton(AppIcons.Settings, nameof(Strings.Action_Settings));
        SettingsButton.Click += (_, _) => _ = main.ShowSettingsAsync();
        NavigationPage.SetTopCommandBar(this, SettingsButton);

        OpenFileButton = new Button { Content = Loc.T(nameof(Strings.Welcome_OpenFile)), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
        OpenFileButton.Click += (_, _) => _ = main.OpenFileAsync();
        OpenAddressButton = new Button { Content = Loc.T(nameof(Strings.MenuItem_OpenUrl)), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
        OpenAddressButton.Click += (_, _) => _ = main.OpenAddressAsync();
        Content = new StackPanel
        {
            Spacing = AppTheme.Space2,
            Width = 240,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { OpenFileButton, OpenAddressButton },
        };
    }

    internal Button OpenFileButton { get; }

    internal Button OpenAddressButton { get; }

    internal IconButton SettingsButton { get; }

    protected override Type StyleKeyOverride => typeof(ContentPage);
}
