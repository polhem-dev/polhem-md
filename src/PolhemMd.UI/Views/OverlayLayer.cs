using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// Shows dialogs as cards over a dimmed page, in the single-view UI. A dialog shown while another is open goes on top
/// of it.
/// </summary>
internal sealed class OverlayLayer : Panel
{
    private static readonly IBrush s_scrim = new SolidColorBrush(Color.FromArgb(0x66, 0, 0, 0));

    /// <summary>Whether a dialog is showing.</summary>
    public bool IsShowing => Children.Count > 0;

    /// <summary>Shows the dialog over the page and waits for its answer.</summary>
    public async Task<TResult> ShowAsync<TResult>(DialogForm<TResult> form)
    {
        var card = new Border
        {
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(AppTheme.Space4 + AppTheme.Space1),
            Margin = new Thickness(AppTheme.Space4),
            MaxWidth = form.Width,
            // Stretch, held to MaxWidth: the card keeps its width, centred, on a wide screen and fills a narrow one.
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            Focusable = true,
            Child = form.Content,
        };
        AppTheme.Bind(card, Border.BackgroundProperty, "SystemControlBackgroundAltHighBrush");
        // The scrim takes the pointer, so the page under it cannot be used while the dialog is open.
        var scrim = new Border { Background = s_scrim, Child = card };
        KeyboardNavigation.SetTabNavigation(scrim, KeyboardNavigationMode.Cycle);
        scrim.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                form.Cancel();
                e.Handled = true;
            }
        };
        var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        Children.Add(scrim);
        Dispatcher.UIThread.Post(() =>
        {
            if (form.Input is { } input)
            {
                input.Focus();
                input.SelectAll();
            }
            else
            {
                card.Focus();
            }
        }, DispatcherPriority.Loaded);
        try
        {
            return await form.Answer;
        }
        finally
        {
            Children.Remove(scrim);
            focused?.Focus();
        }
    }
}
