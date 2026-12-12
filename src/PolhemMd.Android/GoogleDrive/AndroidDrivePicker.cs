using System.Globalization;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using Android.Content;

namespace PolhemMd.GoogleDrive;

/// <summary>
/// Google Picker on a page of the app's site, because Google's sign-in for Android apps has no picker
/// (polhem-dev/polhem-md#263). The page gets the access token in the fragment of its address, which the browser never
/// sends to a server, and sends the picked IDs back to <see cref="MainActivity"/> through an intent address that names
/// the app's package.
/// </summary>
[SupportedOSPlatform("android26.0")]
internal static class AndroidDrivePicker
{
    /// <summary>The scheme of the address the page sends back.</summary>
    public const string Scheme = "polhemmd";

    /// <summary>The host of the address the page sends back.</summary>
    public const string Host = "drive-picked";

    private static readonly Uri s_page = new("https://md.polhem.dev/drive-picker.html");
    private static readonly Lock s_lock = new();
    private static Pending? s_pending;

    /// <summary>
    /// Opens the picker in the browser and waits until the page sends back what was picked, or the user comes back to
    /// the app without picking.
    /// </summary>
    public static async Task<DriveAuthorization> PickAsync(string accessToken, Polhem.OAuth2.TokenResponse token, DrivePick pick, CancellationToken cancellationToken)
    {
        var state = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var pending = new Pending(state, token);
        lock (s_lock)
        {
            s_pending?.Completion.TrySetResult(DriveAuthorization.Cancelled);
            s_pending = pending;
        }
        var fragment = string.Join('&',
            "token=" + Uri.EscapeDataString(accessToken),
            "pick=" + PickName(pick),
            "state=" + state,
            "hl=" + Uri.EscapeDataString(CultureInfo.CurrentUICulture.Name));
        // The state in the query makes each picker a new address. A tab still open on the page would otherwise only move
        // to the new fragment without loading the page again, and a cached copy could be an older page.
        var intent = new Intent(Intent.ActionView, Android.Net.Uri.Parse($"{s_page}?s={state}#{fragment}"));
        intent.AddFlags(ActivityFlags.NewTask);
        Android.App.Application.Context.StartActivity(intent);
        using var registration = cancellationToken.Register(() => pending.Completion.TrySetResult(DriveAuthorization.Cancelled));
        try
        {
            return await pending.Completion.Task;
        }
        finally
        {
            lock (s_lock)
            {
                if (ReferenceEquals(s_pending, pending))
                {
                    s_pending = null;
                }
            }
        }
    }

    /// <summary>Takes the address the page sent back. One with another state is not the waiting picker's and is ignored.</summary>
    public static void Returned(Android.Net.Uri data)
    {
        if (data.Scheme != Scheme || data.Host != Host)
        {
            return;
        }
        Pending? pending;
        lock (s_lock)
        {
            pending = s_pending;
            if (pending is null || !CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.ASCII.GetBytes(data.GetQueryParameter("state") ?? string.Empty),
                System.Text.Encoding.ASCII.GetBytes(pending.State)))
            {
                return;
            }
            pending.Returned = true;
        }
        var ids = (data.GetQueryParameter("ids") ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        pending.Completion.TrySetResult(data.GetQueryParameter("result") switch
        {
            "picked" when ids.Length > 0 => new DriveAuthorization(DriveAuthorizationStatus.Authorized, pending.Token, ids, null),
            "failed" => DriveAuthorization.Failed("Google Drive could not be opened."),
            _ => DriveAuthorization.Cancelled,
        });
    }

    /// <summary>
    /// The app is back in front. A picker that the app left for, and that sent nothing back, was closed without picking,
    /// so it ends as cancelled.
    /// </summary>
    public static void Resumed()
    {
        Pending? pending;
        lock (s_lock)
        {
            pending = s_pending;
            if (pending is null || pending.Returned || !pending.Left)
            {
                return;
            }
        }
        pending.Completion.TrySetResult(DriveAuthorization.Cancelled);
    }

    /// <summary>The app left the screen; a picker waiting then counts the next resume as the user's return.</summary>
    public static void Paused()
    {
        lock (s_lock)
        {
            if (s_pending is { } pending)
            {
                pending.Left = true;
            }
        }
    }

    private static string PickName(DrivePick pick) => pick switch
    {
        DrivePick.Folder => "folder",
        DrivePick.FilesAndFolders => "filesAndFolders",
        _ => "files",
    };

    private sealed class Pending(string state, Polhem.OAuth2.TokenResponse token)
    {
        public string State { get; } = state;

        public Polhem.OAuth2.TokenResponse Token { get; } = token;

        public TaskCompletionSource<DriveAuthorization> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool Left { get; set; }

        public bool Returned { get; set; }
    }
}
