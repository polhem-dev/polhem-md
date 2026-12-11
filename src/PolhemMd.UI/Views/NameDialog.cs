using Avalonia.Controls;
using PolhemMd.Localization;

namespace PolhemMd.Views;

/// <summary>Asks for the name of something to create, such as a new folder on Google Drive.</summary>
internal static class NameDialog
{
    /// <summary>
    /// The dialog, whose answer is the name typed, without the spaces around it, or <see langword="null"/> when it is
    /// cancelled.
    /// </summary>
    /// <param name="titleKey">The key of the dialog's title, which says what is created.</param>
    /// <param name="hintKey">The key of the line under the title, which says where it goes.</param>
    /// <param name="createKey">The key of the button that creates it.</param>
    /// <param name="emptyKey">The key of what to say when no name is typed.</param>
    public static DialogForm<string?> Create(string titleKey, string hintKey, string createKey, string emptyKey)
    {
        var form = new DialogForm<string?>(Loc.T(titleKey), 440, null);
        var input = new TextBox();
        var error = DialogLayout.Error();
        var create = DialogLayout.Button(Loc.T(createKey), isDefault: true);
        var cancel = DialogLayout.CancelButton();
        create.Click += (_, _) =>
        {
            if (input.Text?.Trim() is { Length: > 0 } name)
            {
                form.Close(name);
            }
            else
            {
                error.Text = Loc.T(emptyKey);
                error.IsVisible = true;
            }
        };
        cancel.Click += (_, _) => form.Cancel();
        form.Input = input;
        form.Content = DialogLayout.Stack(DialogLayout.Heading(form.Title), DialogLayout.Text(Loc.T(hintKey)), input, error, DialogLayout.Buttons(cancel, create));
        return form;
    }
}
