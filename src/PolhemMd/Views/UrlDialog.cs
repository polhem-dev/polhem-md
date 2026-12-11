using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Documents;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>Asks for the web address of a Markdown document to open.</summary>
internal static class UrlDialog
{
    /// <summary>
    /// Shows the dialog, filled in with <paramref name="suggestion"/> when it is an address, and returns the address
    /// typed, or <see langword="null"/> when the dialog is cancelled.
    /// </summary>
    public static async Task<Uri?> ShowAsync(Window owner, string? suggestion)
    {
        Uri? result = null;
        var dialog = new Window
        {
            Width = 520,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        LocBindings.Bind(dialog, Window.TitleProperty, nameof(Strings.Url_Title));
        var input = new TextBox { Text = RemoteAddress.TryParse(suggestion, out var suggested) ? suggested.ToString() : string.Empty, PlaceholderText = "https://" };
        var error = AppTheme.Bind(new TextBlock { TextWrapping = TextWrapping.Wrap, IsVisible = false }, TextBlock.ForegroundProperty, AppTheme.ErrorText);
        var open = LocBindings.Bind(new Button { MinWidth = 84, IsDefault = true, HorizontalContentAlignment = HorizontalAlignment.Center }, ContentControl.ContentProperty, nameof(Strings.Url_Open));
        open.Classes.Add("accent");
        var cancel = LocBindings.Bind(new Button { MinWidth = 84, IsCancel = true, HorizontalContentAlignment = HorizontalAlignment.Center }, ContentControl.ContentProperty, nameof(Strings.Action_Cancel));
        open.Click += (_, _) =>
        {
            if (RemoteAddress.TryParse(input.Text, out var address))
            {
                result = address;
                dialog.Close();
            }
            else
            {
                error.Text = Loc.T(nameof(Strings.Url_Invalid));
                error.IsVisible = true;
            }
        };
        cancel.Click += (_, _) => dialog.Close();
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(AppTheme.Space4 + AppTheme.Space1),
            Spacing = AppTheme.Space2,
            Children =
            {
                LocBindings.Bind(new TextBlock { FontWeight = FontWeight.SemiBold, FontSize = 15 }, TextBlock.TextProperty, nameof(Strings.Url_Title)),
                LocBindings.Bind(AppTheme.Secondary(new TextBlock { TextWrapping = TextWrapping.Wrap }), TextBlock.TextProperty, nameof(Strings.Url_Hint)),
                input,
                error,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = AppTheme.Space2,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, AppTheme.Space2, 0, 0),
                    Children = { cancel, open },
                },
            },
        };
        dialog.Opened += (_, _) =>
        {
            input.Focus();
            input.SelectAll();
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
