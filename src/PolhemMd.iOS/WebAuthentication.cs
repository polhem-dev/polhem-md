using System.Runtime.Versioning;
using AuthenticationServices;
using Foundation;
using UIKit;

namespace PolhemMd;

/// <summary>
/// Opens a sign-in page in <see cref="ASWebAuthenticationSession"/>, the system's browser session for signing in, and
/// waits for the redirect to the app's URI scheme.
/// </summary>
[SupportedOSPlatform("ios")]
internal sealed class WebAuthentication : NSObject, IASWebAuthenticationPresentationContextProviding
{
    private static readonly WebAuthentication s_presenter = new();

    /// <summary>
    /// Opens <paramref name="address"/> and returns the address the page redirected to, or throws
    /// <see cref="OperationCanceledException"/> when the user closed the page or the authentication was cancelled.
    /// </summary>
    /// <exception cref="NSErrorException">The session could not be opened.</exception>
    public static async Task<Uri> AuthenticateAsync(Uri address, Uri redirect, CancellationToken cancellationToken)
    {
        var done = new TaskCompletionSource<Uri>(TaskCreationOptions.RunContinuationsAsynchronously);
        ASWebAuthenticationSession? session = null;
        UIApplication.SharedApplication.InvokeOnMainThread(() =>
        {
            session = new ASWebAuthenticationSession(new NSUrl(address.AbsoluteUri), redirect.Scheme, (callback, error) =>
            {
                if (callback?.AbsoluteString is { } back)
                {
                    done.TrySetResult(new Uri(back));
                }
                else if (error is null || error.Code == (long)ASWebAuthenticationSessionErrorCode.CanceledLogin)
                {
                    done.TrySetCanceled();
                }
                else
                {
                    done.TrySetException(new NSErrorException(error));
                }
            })
            {
                PresentationContextProvider = s_presenter,
            };
            if (!session.Start())
            {
                done.TrySetException(new InvalidOperationException("The sign-in page could not be opened."));
            }
        });
        await using var registration = cancellationToken.Register(() =>
        {
            UIApplication.SharedApplication.InvokeOnMainThread(() => session?.Cancel());
            done.TrySetCanceled(cancellationToken);
        });
        return await done.Task;
    }

    public UIWindow GetPresentationAnchor(ASWebAuthenticationSession session) =>
        UIApplication.SharedApplication.ConnectedScenes.OfType<UIWindowScene>().SelectMany(s => s.Windows).FirstOrDefault(w => w.IsKeyWindow)
        ?? UIApplication.SharedApplication.ConnectedScenes.OfType<UIWindowScene>().SelectMany(s => s.Windows).First();
}
