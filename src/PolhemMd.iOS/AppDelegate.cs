using Avalonia;
using Avalonia.iOS;
using Foundation;

namespace PolhemMd;

[Register("AppDelegate")]
#pragma warning disable CA1711 // "Delegate" is the iOS naming convention for the application delegate.
internal sealed partial class AppDelegate : AvaloniaAppDelegate<SingleViewApp>
#pragma warning restore CA1711
{
    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder) =>
        base.CustomizeAppBuilder(builder).WithInterFont();
}
