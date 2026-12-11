using Avalonia.Controls;
using PolhemMd.Localization;

namespace PolhemMd.Views;

/// <summary>The single-view UI's settings page.</summary>
internal sealed class AppSettingsPage : ContentPage
{
    public AppSettingsPage()
    {
        Header = MainView.PageTitle(Loc.T(nameof(Strings.Settings_Title)));
    }

    protected override Type StyleKeyOverride => typeof(ContentPage);
}
