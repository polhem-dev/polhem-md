using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>Asks for the name of something to create, such as a new folder on Google Drive.</summary>
internal static class NameDialog
{
    /// <summary>
    /// Shows the dialog and returns the name typed, without the spaces around it, or <see langword="null"/> when the
    /// dialog is cancelled.
    /// </summary>
    /// <param name="owner">The window the dialog shows over.</param>
    /// <param name="titleKey">The key of the dialog's title, which says what is created.</param>
    /// <param name="hintKey">The key of the line under the title, which says where it goes.</param>
    /// <param name="createKey">The key of the button that creates it.</param>
    /// <param name="emptyKey">The key of what to say when no name is typed.</param>
    public static async Task<string?> ShowAsync(Window owner, string titleKey, string hintKey, string createKey, string emptyKey)
    {
        string? result = null;
        var dialog = new Window
        {
            Width = 440,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        LocBindings.Bind(dialog, Window.TitleProperty, titleKey);
        var input = new TextBox();
        var error = AppTheme.Bind(new TextBlock { TextWrapping = TextWrapping.Wrap, IsVisible = false }, TextBlock.ForegroundProperty, AppTheme.ErrorText);
        var create = LocBindings.Bind(new Button { MinWidth = 84, IsDefault = true, HorizontalContentAlignment = HorizontalAlignment.Center }, ContentControl.ContentProperty, createKey);
        create.Classes.Add("accent");
        var cancel = LocBindings.Bind(new Button { MinWidth = 84, IsCancel = true, HorizontalContentAlignment = HorizontalAlignment.Center }, ContentControl.ContentProperty, nameof(Strings.Action_Cancel));
        create.Click += (_, _) =>
        {
            if (input.Text?.Trim() is { Length: > 0 } name)
            {
                result = name;
                dialog.Close();
            }
            else
            {
                error.Text = Loc.T(emptyKey);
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
                LocBindings.Bind(new TextBlock { FontWeight = FontWeight.SemiBold, FontSize = 15 }, TextBlock.TextProperty, titleKey),
                LocBindings.Bind(AppTheme.Secondary(new TextBlock { TextWrapping = TextWrapping.Wrap }), TextBlock.TextProperty, hintKey),
                input,
                error,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = AppTheme.Space2,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, AppTheme.Space2, 0, 0),
                    Children = { cancel, create },
                },
            },
        };
        dialog.Opened += (_, _) => input.Focus();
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
