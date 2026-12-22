using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.GitHub;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// Connects GitHub: a button, then what connecting waits for, the code to enter on GitHub or the popup GitHub opened in,
/// with a way to stop, and why it failed when it did.
/// </summary>
internal sealed class GitHubConnectForm : UserControl
{
    private readonly IGitHubSession _session;
    private readonly Button _connect;
    private readonly Control _waiting;
    private readonly SelectableTextBlock _codeText;
    private readonly Button _openGitHub;
    private readonly TextBlock _codeWaiting;
    private readonly TextBlock _popupWaiting;
    private readonly TextBlock _finishing;
    private readonly Button _cancel;
    private readonly TextBlock _error;
    private CancellationTokenSource? _signingIn;
    private GitHubDeviceCode? _device;

    /// <param name="session">The GitHub sign-in.</param>
    /// <param name="centered">Whether the parts are centered, as in the middle of an empty view.</param>
    public GitHubConnectForm(IGitHubSession session, bool centered)
    {
        _session = session;
        var alignment = centered ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        var textAlignment = centered ? TextAlignment.Center : TextAlignment.Left;

        _connect = LocBindings.Bind(new Button { HorizontalAlignment = alignment }, ContentProperty, nameof(Strings.GitHub_Connect));
        _connect.Classes.Add("accent");
        _connect.Click += (_, _) => _ = SignInAsync();
        _codeText = new SelectableTextBlock { FontSize = 22, FontWeight = FontWeight.SemiBold, FontFamily = AppFonts.Code, HorizontalAlignment = alignment };
        _openGitHub = LocBindings.Bind(new Button { IsEnabled = false }, ContentProperty, nameof(Strings.GitHub_SignInOpen));
        _openGitHub.Classes.Add("accent");
        _openGitHub.Click += (_, _) => _ = OpenGitHubAsync();
        _codeWaiting = Note(nameof(Strings.GitHub_SignInWaiting), textAlignment);
        _codeWaiting.IsVisible = false;
        _popupWaiting = Note(nameof(Strings.GitHub_PopupWaiting), textAlignment);
        _finishing = Note(nameof(Strings.Connections_Connecting), textAlignment);
        _cancel = LocBindings.Bind(
            new Button { HorizontalAlignment = alignment },
            ContentProperty,
            centered && !session.ConnectsWithCode ? nameof(Strings.GitHub_CancelConnecting) : nameof(Strings.Action_Cancel));
        _cancel.Click += (_, _) => Cancel();
        _waiting = new StackPanel { Spacing = AppTheme.Space2, IsVisible = false };
        ((StackPanel)_waiting).Children.AddRange(session.ConnectsWithCode
            ? [_codeText, new StackPanel { Orientation = Orientation.Horizontal, Spacing = AppTheme.Space2, HorizontalAlignment = alignment, Children = { _openGitHub, _cancel } }, _codeWaiting]
            : [_popupWaiting, _finishing, _cancel]);
        _error = AppTheme.Bind(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, TextAlignment = textAlignment, IsVisible = false }, TextBlock.ForegroundProperty, AppTheme.ErrorText);
        Content = new StackPanel { Spacing = AppTheme.Space3, Children = { _connect, _waiting, _error } };
    }

    /// <summary>Raised when <see cref="IsConnecting"/> changed.</summary>
    public event EventHandler? ConnectingChanged;

    /// <summary>Raised once GitHub is connected.</summary>
    public event EventHandler? Connected;

    /// <summary>Whether connecting is under way.</summary>
    public bool IsConnecting => _signingIn is not null;

    /// <summary>The code GitHub asks for while connecting, or <see langword="null"/>; for tests.</summary>
    internal string? Code => _waiting.IsVisible && _session.ConnectsWithCode ? _codeText.Text : null;

    /// <summary>Why connecting failed, if it did; for tests.</summary>
    internal string? Error => _error.IsVisible ? _error.Text : null;

    /// <summary>Stops connecting, as the Cancel button does.</summary>
    public void Cancel() => _signingIn?.Cancel();

    /// <summary>Takes away the error of an earlier try.</summary>
    public void ClearError() => _error.IsVisible = false;

    /// <summary>Connects GitHub, as the Connect button does; returns once connected, or once it ended otherwise.</summary>
    internal async Task SignInAsync()
    {
        if (_signingIn is not null)
        {
            return;
        }
        using var cancel = new CancellationTokenSource();
        _signingIn = cancel;
        _connect.IsVisible = false;
        _error.IsVisible = false;
        _codeText.Text = "…";
        _codeWaiting.IsVisible = false;
        _openGitHub.IsEnabled = false;
        _popupWaiting.IsVisible = true;
        _finishing.IsVisible = false;
        _cancel.IsVisible = true;
        _waiting.IsVisible = true;
        ConnectingChanged?.Invoke(this, EventArgs.Empty);
        var connected = false;
        try
        {
            // WARNING: nothing may be awaited before this call, or a browser blocks the popup it opens.
            await _session.ConnectAsync(ShowProgress, cancel.Token);
            connected = true;
        }
        catch (OperationCanceledException)
        {
            // The user cancelled connecting, or closed GitHub's window.
        }
        catch (GitHubException ex)
        {
            _error.Text = Loc.F(nameof(Strings.GitHub_SignInFailed), ex.Message);
            _error.IsVisible = true;
        }
        finally
        {
            _signingIn = null;
            _device = null;
            _waiting.IsVisible = false;
            _connect.IsVisible = true;
            ConnectingChanged?.Invoke(this, EventArgs.Empty);
        }
        if (connected)
        {
            Connected?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Shows the code to enter, or, without one, that GitHub's popup is done and connecting goes on.</summary>
    private void ShowProgress(GitHubDeviceCode? device)
    {
        if (device is null)
        {
            _popupWaiting.IsVisible = false;
            _finishing.IsVisible = true;
            _cancel.IsVisible = false;
            return;
        }
        _device = device;
        _codeText.Text = device.UserCode;
        _openGitHub.IsEnabled = true;
    }

    /// <summary>Copies the code and opens GitHub's page to enter it.</summary>
    private async Task OpenGitHubAsync()
    {
        if (_device is not { } device || TopLevel.GetTopLevel(this) is not { } top)
        {
            return;
        }
        if (top.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(device.UserCode);
        }
        await top.Launcher.LaunchUriAsync(device.VerificationUri);
        _codeWaiting.IsVisible = true;
    }

    private static TextBlock Note(string key, TextAlignment alignment) => LocBindings.Bind(
        AppTheme.Secondary(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, TextAlignment = alignment }), TextBlock.TextProperty, key);
}
