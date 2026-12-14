using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using PolhemMd.Localization;

namespace PolhemMd.Views;

/// <summary>
/// Says, the first time a document is saved by download, where the file goes and that the file opened stays as it was
/// (polhem-dev/polhem-md#312).
/// </summary>
internal static class DownloadSaveDialog
{
    /// <summary>
    /// The dialog, whose answer is whether to download <paramref name="fileName"/>. Where the document was read from a
    /// file, <paramref name="opened"/>, it says that file stays as it was.
    /// </summary>
    public static DialogForm<bool> Create(string fileName, bool opened)
    {
        var title = Loc.T(nameof(Strings.DownloadSave_Title));
        var form = new DialogForm<bool>(title, 440, cancelled: false) { ShowsIcon = true };
        var desktop = new HyperlinkButton
        {
            Content = Loc.T(nameof(Strings.DownloadSave_DesktopApp)),
            Padding = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        desktop.Click += (_, _) => _ = TopLevel.GetTopLevel(desktop)?.Launcher.LaunchUriAsync(ProjectLinks.SiteIn(Loc.Language));
        var download = DialogLayout.Button(Loc.T(nameof(Strings.Action_Download)), isDefault: true);
        download.Click += (_, _) => form.Close(true);
        var cancel = DialogLayout.CancelButton();
        cancel.Click += (_, _) => form.Close(false);
        var buttons = DialogLayout.Buttons(cancel, download);
        DockPanel.SetDock(buttons, Dock.Right);
        desktop.Margin = new Thickness(0, buttons.Margin.Top, 0, 0);
        var content = DialogLayout.Stack(
            DialogLayout.Heading(title),
            new TextBlock { Text = Loc.F(nameof(Strings.DownloadSave_Text), fileName), TextWrapping = Avalonia.Media.TextWrapping.Wrap },
            DialogLayout.Text(Loc.T(nameof(Strings.DownloadSave_Kept))),
            DialogLayout.Text(Loc.T(nameof(Strings.DownloadSave_Direct))),
            new DockPanel { Children = { buttons, desktop } });
        // A new document was read from no file, so there is none to stay as it was.
        content.Children[2].IsVisible = opened;
        form.Content = content;
        return form;
    }
}
