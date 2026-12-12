using Android.App;
using Android.Runtime;
using Avalonia;
using Avalonia.Android;

namespace PolhemMd;

[Application]
internal sealed class MainApplication : AvaloniaAndroidApplication<AndroidApp>
{
    public MainApplication(nint javaReference, JniHandleOwnership transfer)
        : base(javaReference, transfer)
    {
    }

    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder) =>
        base.CustomizeAppBuilder(builder).WithInterFont();
}
