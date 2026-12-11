using Avalonia.Controls;
using PolhemMd.Documents;
using PolhemMd.Localization;

namespace PolhemMd.Views;

/// <summary>Asks for the web address of a Markdown document to open.</summary>
internal static class UrlDialog
{
    /// <summary>
    /// The dialog, filled in with <paramref name="suggestion"/> when it is an address, whose answer is the address typed,
    /// or <see langword="null"/> when it is cancelled.
    /// </summary>
    public static DialogForm<Uri?> Create(string? suggestion)
    {
        var form = new DialogForm<Uri?>(Loc.T(nameof(Strings.Url_Title)), 520, null);
        var input = new TextBox { Text = RemoteAddress.TryParse(suggestion, out var suggested) ? suggested.ToString() : string.Empty, PlaceholderText = "https://" };
        var error = DialogLayout.Error();
        var open = DialogLayout.Button(Loc.T(nameof(Strings.Url_Open)), isDefault: true);
        var cancel = DialogLayout.CancelButton();
        open.Click += (_, _) =>
        {
            if (RemoteAddress.TryParse(input.Text, out var address))
            {
                form.Close(address);
            }
            else
            {
                error.Text = Loc.T(nameof(Strings.Url_Invalid));
                error.IsVisible = true;
            }
        };
        cancel.Click += (_, _) => form.Cancel();
        form.Input = input;
        form.Content = DialogLayout.Stack(DialogLayout.Heading(form.Title), DialogLayout.Text(Loc.T(nameof(Strings.Url_Hint))), input, error, DialogLayout.Buttons(cancel, open));
        return form;
    }
}
