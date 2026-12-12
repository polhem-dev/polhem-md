using Android.App;
using Android.Content;
using Android.Content.PM;
using Avalonia.Android;

namespace PolhemMd;

// The app runs as one task, so the address the Drive picker page sends back (polhem-dev/polhem-md#263) returns to the
// activity already open, through OnNewIntent, instead of starting a second one.
[Activity(
    Label = "Polhem MD",
    Theme = "@style/PolhemMd.Theme",
    Icon = "@mipmap/appicon",
    MainLauncher = true,
    LaunchMode = LaunchMode.SingleTask,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.ScreenLayout
        | ConfigChanges.SmallestScreenSize | ConfigChanges.UiMode | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden)]
[IntentFilter(
    [Intent.ActionView],
    Categories = [Intent.CategoryDefault, Intent.CategoryBrowsable],
    DataScheme = GoogleDrive.AndroidDrivePicker.Scheme,
    DataHost = GoogleDrive.AndroidDrivePicker.Host)]
internal sealed class MainActivity : AvaloniaMainActivity
{
    private static readonly Lock s_pendingLock = new();
    private static readonly Dictionary<int, TaskCompletionSource<(Result Code, Intent? Data)>> s_pending = [];
    private static int s_nextRequest = 0x5000;
    private static WeakReference<MainActivity>? s_current;

    /// <summary>The activity on screen, if any, which starts the screens other apps show for this one.</summary>
    public static MainActivity? Current => s_current is { } current && current.TryGetTarget(out var activity) ? activity : null;

    /// <summary>
    /// Shows the screen <paramref name="sender"/> starts, such as Google's consent screen, and waits until the user leaves
    /// it. A result that never comes, because Android closed the app meanwhile, ends with
    /// <paramref name="cancellationToken"/>.
    /// </summary>
    public async Task<(Result Code, Intent? Data)> StartForResultAsync(IntentSender sender, CancellationToken cancellationToken)
    {
        var completion = new TaskCompletionSource<(Result, Intent?)>(TaskCreationOptions.RunContinuationsAsynchronously);
        int request;
        lock (s_pendingLock)
        {
            request = s_nextRequest++;
            s_pending[request] = completion;
        }
        try
        {
            StartIntentSenderForResult(sender, request, null, 0, 0, 0);
            using var registration = cancellationToken.Register(() => completion.TrySetCanceled(cancellationToken));
            return await completion.Task;
        }
        finally
        {
            lock (s_pendingLock)
            {
                s_pending.Remove(request);
            }
        }
    }

    protected override void OnCreate(Android.OS.Bundle? savedInstanceState)
    {
        s_current = new WeakReference<MainActivity>(this);
        base.OnCreate(savedInstanceState);
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        if (intent?.Data is { } data)
        {
            GoogleDrive.AndroidDrivePicker.Returned(data);
        }
    }

    protected override void OnPause()
    {
        base.OnPause();
        GoogleDrive.AndroidDrivePicker.Paused();
    }

    protected override void OnResume()
    {
        base.OnResume();
        // OnNewIntent comes before this, so a picker still waiting here was closed without picking.
        GoogleDrive.AndroidDrivePicker.Resumed();
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        TaskCompletionSource<(Result, Intent?)>? completion;
        lock (s_pendingLock)
        {
            s_pending.TryGetValue(requestCode, out completion);
        }
        if (completion is null)
        {
            base.OnActivityResult(requestCode, resultCode, data);
            return;
        }
        completion.TrySetResult((resultCode, data));
    }
}
