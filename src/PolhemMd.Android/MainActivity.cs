using Android.App;
using Android.Content.PM;
using Avalonia.Android;

namespace PolhemMd;

[Activity(
    Label = "Polhem MD",
    Theme = "@style/PolhemMd.Theme",
    Icon = "@mipmap/appicon",
    MainLauncher = true,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.ScreenLayout
        | ConfigChanges.SmallestScreenSize | ConfigChanges.UiMode | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden)]
internal sealed class MainActivity : AvaloniaMainActivity
{
}
