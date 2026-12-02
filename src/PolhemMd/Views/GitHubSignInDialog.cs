using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.GitHub;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// Signs the user in to GitHub: shows the code to enter on GitHub, opens the page for it, and waits until the user did.
/// </summary>
internal static class GitHubSignInDialog
{
    /// <summary>Shows the dialog and returns whether the user signed in.</summary>
    public static async Task<bool> ShowAsync(Window owner, GitHubSession session)
    {
        var signedIn = false;
        using var cancel = new CancellationTokenSource();
        var dialog = new Window
        {
            Width = 460,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        Loc.Bind(dialog, Window.TitleProperty, nameof(Strings.GitHub_SignInTitle));
        var code = new SelectableTextBlock { FontSize = 28, FontWeight = FontWeight.SemiBold, FontFamily = AppFonts.Code, HorizontalAlignment = HorizontalAlignment.Center, Text = "…" };
        var waiting = AppTheme.Secondary(new TextBlock { TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Center, IsVisible = false });
        Loc.Bind(waiting, TextBlock.TextProperty, nameof(Strings.GitHub_SignInWaiting));
        var error = AppTheme.Bind(new TextBlock { TextWrapping = TextWrapping.Wrap, IsVisible = false }, TextBlock.ForegroundProperty, AppTheme.ErrorText);
        var open = Loc.Bind(new Button { IsDefault = true, IsEnabled = false, HorizontalAlignment = HorizontalAlignment.Center }, ContentControl.ContentProperty, nameof(Strings.GitHub_SignInOpen));
        open.Classes.Add("accent");
        var close = Loc.Bind(new Button { MinWidth = 84, IsCancel = true, HorizontalContentAlignment = HorizontalAlignment.Center }, ContentControl.ContentProperty, nameof(Strings.Action_Cancel));
        close.Click += (_, _) => dialog.Close();
        dialog.Closed += (_, _) => cancel.Cancel();
        dialog.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                dialog.Close();
            }
        };
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(AppTheme.Space4 + AppTheme.Space1),
            Spacing = AppTheme.Space3,
            Children =
            {
                Loc.Bind(new TextBlock { FontWeight = FontWeight.SemiBold, FontSize = 15 }, TextBlock.TextProperty, nameof(Strings.GitHub_SignInTitle)),
                Loc.Bind(AppTheme.Secondary(new TextBlock { TextWrapping = TextWrapping.Wrap }), TextBlock.TextProperty, nameof(Strings.GitHub_SignInHint)),
                code,
                open,
                waiting,
                error,
                new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { close } },
            },
        };

        async Task SignInAsync()
        {
            try
            {
                var device = await session.SignIn.StartAsync(cancel.Token);
                code.Text = device.UserCode;
                open.IsEnabled = true;
                open.Click += async (_, _) =>
                {
                    if (dialog.Clipboard is { } clipboard)
                    {
                        await clipboard.SetTextAsync(device.UserCode);
                    }
                    await dialog.Launcher.LaunchUriAsync(device.VerificationUri);
                    waiting.IsVisible = true;
                };
                var token = await session.SignIn.WaitAsync(device, cancel.Token);
                await session.SignedInAsync(token);
                signedIn = true;
                dialog.Close();
            }
            catch (OperationCanceledException) when (cancel.IsCancellationRequested)
            {
                // The user closed the dialog.
            }
            catch (GitHubException ex)
            {
                waiting.IsVisible = false;
                open.IsEnabled = false;
                error.Text = Loc.F(nameof(Strings.GitHub_SignInFailed), ex.Message);
                error.IsVisible = true;
            }
        }

        dialog.Opened += (_, _) => _ = SignInAsync();
        await dialog.ShowDialog(owner);
        return signedIn;
    }
}
