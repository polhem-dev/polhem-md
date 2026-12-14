using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Platform;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// Shows dialogs as cards over a dimmed page, in the single-view UI. A dialog shown while another is open goes on top
/// of it. While the on-screen keyboard is up, the dialogs are centred in the part of the screen it leaves, so the field
/// typed in and the dialog's buttons stay in sight.
/// </summary>
internal sealed class OverlayLayer : Panel
{
    private static readonly IBrush s_scrim = new SolidColorBrush(Color.FromArgb(0x66, 0, 0, 0));
    private static readonly BoxShadows s_cardShadow = BoxShadows.Parse("0 8 32 0 #66000000");
    private IInputPane? _inputPane;
    private Rect _occluded;

    /// <summary>How much of the layer's bottom the on-screen keyboard covers.</summary>
    internal double KeyboardInset { get; private set; }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _inputPane = TopLevel.GetTopLevel(this)?.InputPane;
        if (_inputPane is not null)
        {
            _inputPane.StateChanged += OnInputPaneChanged;
            _occluded = _inputPane.State == InputPaneState.Open ? _inputPane.OccludedRect : default;
        }
        UpdateKeyboardInset();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_inputPane is not null)
        {
            _inputPane.StateChanged -= OnInputPaneChanged;
            _inputPane = null;
        }
        base.OnDetachedFromVisualTree(e);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var arranged = base.ArrangeOverride(finalSize);
        if (_occluded.Height > 0)
        {
            // The layer's place on the screen decides how much of it the keyboard covers, as the screen turns.
            Dispatcher.UIThread.Post(UpdateKeyboardInset, DispatcherPriority.Background);
        }
        return arranged;
    }

    /// <summary>Takes the area the keyboard covers, in the top level's coordinates; for tests.</summary>
    internal void OnKeyboard(Rect occluded)
    {
        _occluded = occluded;
        UpdateKeyboardInset();
    }

    private void OnInputPaneChanged(object? sender, InputPaneStateEventArgs e) =>
        OnKeyboard(e.NewState == InputPaneState.Open ? e.EndRect : default);

    private void UpdateKeyboardInset()
    {
        var inset = 0.0;
        if (_occluded.Height > 0 && TopLevel.GetTopLevel(this) is { } top && this.TranslatePoint(new Point(0, Bounds.Height), top) is { } bottom)
        {
            inset = Math.Clamp(bottom.Y - _occluded.Y, 0, Bounds.Height);
        }
        if (Math.Abs(inset - KeyboardInset) < 0.5)
        {
            return;
        }
        KeyboardInset = inset;
        foreach (var scrim in Children.OfType<Border>())
        {
            scrim.Padding = new Thickness(0, 0, 0, inset);
        }
    }

    /// <summary>Whether a dialog is showing.</summary>
    public bool IsShowing => Children.Count > 0;

    /// <summary>Shows the dialog over the page and waits for its answer.</summary>
    public async Task<TResult> ShowAsync<TResult>(DialogForm<TResult> form)
    {
        var card = new Border
        {
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1),
            BoxShadow = s_cardShadow,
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
        AppTheme.Bind(card, Border.BorderBrushProperty, AppTheme.DialogBorder);
        // The scrim takes the pointer, so the page under it cannot be used while the dialog is open.
        var scrim = new Border { Background = s_scrim, Padding = new Thickness(0, 0, 0, KeyboardInset), Child = card };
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
