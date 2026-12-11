namespace PolhemMd.Views;

/// <summary>A small question with a choice of buttons.</summary>
internal static class MessageDialog
{
    /// <summary>
    /// The message, whose answer is the index of the button picked. The first button is the default (Enter); Escape or
    /// closing the dialog picks the last.
    /// </summary>
    public static DialogForm<int> Create(string title, string message, params string[] buttons)
    {
        var form = new DialogForm<int>(title, 420, buttons.Length - 1) { ShowsIcon = true };
        var row = DialogLayout.Buttons();
        for (var i = 0; i < buttons.Length; i++)
        {
            var index = i;
            var button = DialogLayout.Button(buttons[i], isDefault: i == 0);
            button.Click += (_, _) => form.Close(index);
            row.Children.Add(button);
        }
        form.Content = DialogLayout.Stack(DialogLayout.Heading(title), DialogLayout.Text(message), row);
        return form;
    }
}
