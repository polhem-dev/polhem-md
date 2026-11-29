using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>A small modal question with a choice of buttons.</summary>
internal static class MessageDialog
{
    /// <summary>
    /// Shows the message and returns the index of the button picked. The first button is the default (Enter); Escape
    /// or closing the dialog picks the last.
    /// </summary>
    public static async Task<int> ShowAsync(Window owner, string title, string message, params string[] buttons)
    {
        var result = buttons.Length - 1;
        var dialog = new Window
        {
            Title = title,
            Width = 420,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = AppTheme.Space2, HorizontalAlignment = HorizontalAlignment.Right };
        for (var i = 0; i < buttons.Length; i++)
        {
            var index = i;
            var button = new Button { Content = buttons[i], MinWidth = 84, HorizontalContentAlignment = HorizontalAlignment.Center, IsDefault = i == 0 };
            if (i == 0)
            {
                button.Classes.Add("accent");
            }
            button.Click += (_, _) =>
            {
                result = index;
                dialog.Close();
            };
            row.Children.Add(button);
        }

        var text = new StackPanel
        {
            Spacing = AppTheme.Space2,
            Children =
            {
                new TextBlock { Text = title, FontWeight = FontWeight.SemiBold, FontSize = 15 },
                AppTheme.Secondary(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap }),
            },
        };
        var icon = new Image { Source = AppTheme.AppIcon, Width = 48, Height = 48, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, AppTheme.Space4, 0) };
        var body = new DockPanel();
        DockPanel.SetDock(icon, Dock.Left);
        body.Children.Add(icon);
        body.Children.Add(text);
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(AppTheme.Space4 + AppTheme.Space1),
            Spacing = AppTheme.Space4 + AppTheme.Space1,
            Children = { body, row },
        };
        dialog.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                dialog.Close();
            }
        };
        await dialog.ShowDialog(owner);
        return result;
    }
}
