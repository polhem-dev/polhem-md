using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>The parts every dialog's content is made of, so the dialogs look alike wherever they show.</summary>
internal static class DialogLayout
{
    /// <summary>The bold line at the top of a dialog.</summary>
    public static TextBlock Heading(string text) => new() { Text = text, FontWeight = FontWeight.SemiBold, FontSize = 15, TextWrapping = TextWrapping.Wrap };

    /// <summary>A line of explanation under the heading.</summary>
    public static TextBlock Text(string text) => AppTheme.Secondary(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap });

    /// <summary>The line that says what is wrong with what was typed, hidden until there is something to say.</summary>
    public static TextBlock Error() => AppTheme.Bind(new TextBlock { TextWrapping = TextWrapping.Wrap, IsVisible = false }, TextBlock.ForegroundProperty, AppTheme.ErrorText);

    /// <summary>
    /// A dialog button. The default one is filled with the accent colour and answers Enter; the cancel one answers
    /// Escape.
    /// </summary>
    public static Button Button(string text, bool isDefault = false, bool isCancel = false)
    {
        var button = new Button { Content = text, MinWidth = 84, HorizontalContentAlignment = HorizontalAlignment.Center, IsDefault = isDefault, IsCancel = isCancel };
        if (isDefault)
        {
            button.Classes.Add("accent");
        }
        return button;
    }

    /// <summary>The button that cancels a dialog.</summary>
    public static Button CancelButton() => Button(Loc.T(nameof(Strings.Action_Cancel)), isCancel: true);

    /// <summary>The row of buttons at the bottom right of a dialog.</summary>
    public static StackPanel Buttons(params Control[] buttons)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = AppTheme.Space2, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, AppTheme.Space2, 0, 0) };
        row.Children.AddRange(buttons);
        return row;
    }

    /// <summary>The content of a dialog: its parts, one under the other.</summary>
    public static StackPanel Stack(params Control[] parts)
    {
        var stack = new StackPanel { Spacing = AppTheme.Space2 };
        stack.Children.AddRange(parts);
        return stack;
    }
}
