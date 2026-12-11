using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Threading;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>Shows a dialog in a small modal window of its own, over its owner.</summary>
internal static class DialogWindow
{
    /// <summary>Shows the dialog over <paramref name="owner"/> and waits for its answer.</summary>
    public static async Task<TResult> ShowAsync<TResult>(Window owner, DialogForm<TResult> form)
    {
        Control content = form.Content;
        if (form.ShowsIcon)
        {
            var icon = new Image { Source = AppTheme.AppIcon, Width = 48, Height = 48, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, AppTheme.Space4, 0) };
            var body = new DockPanel();
            DockPanel.SetDock(icon, Dock.Left);
            body.Children.Add(icon);
            body.Children.Add(content);
            content = body;
        }
        var dialog = new Window
        {
            Title = form.Title,
            Width = form.Width,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new Border { Padding = new Thickness(AppTheme.Space4 + AppTheme.Space1), Child = content },
        };
        dialog.Opened += (_, _) =>
        {
            form.Input?.Focus();
            form.Input?.SelectAll();
        };
        dialog.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                form.Cancel();
            }
        };
        dialog.Closed += (_, _) => form.Cancel();
        _ = form.Answer.ContinueWith(_ => dialog.Close(), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.FromCurrentSynchronizationContext());
        await dialog.ShowDialog(owner);
        return await form.Answer;
    }
}
