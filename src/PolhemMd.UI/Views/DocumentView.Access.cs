using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using PolhemMd.Documents;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The folders beside a document that the App Sandbox keeps the app from reading until the user allows them: the bar
/// that asks for the folder of the images held back, and the question a link to a file there asks first.
/// </summary>
internal sealed partial class DocumentView
{
    private Border _accessBar = null!;
    private TextBlock _accessBarText = null!;

    /// <summary>Whether the bar that asks for a folder's access shows; for tests.</summary>
    internal bool ShowsAccessBar => _accessBar.IsVisible;

    /// <summary>
    /// Asks the user to choose a folder for the app to read, starting at the folder given, and returns the one chosen, or
    /// <see langword="null"/>. Tests put an answer here, as the folder picker cannot be shown in them.
    /// </summary>
    internal Func<string, Task<string?>> ChooseFolderToAllow { get; set; } = null!;

    /// <summary>Asks for the folder of the images held back, and shows them once it is allowed, as the bar's button does.</summary>
    internal async Task AllowHeldBackFolderAsync()
    {
        if (FoldersNeeded().FirstOrDefault() is { } folder)
        {
            await AllowFolderAsync(folder);
        }
    }

    /// <summary>Asks the user to allow the folder, and loads again the images it held back. Returns whether it was allowed.</summary>
    private async Task<bool> AllowFolderAsync(string folder)
    {
        if (await ChooseFolderToAllow(folder) is not { } chosen)
        {
            return false;
        }
        _appSession.FolderAccess.Allow(chosen);
        _viewer.ReloadHeldBackImages();
        UpdateAccessBar();
        return _appSession.FolderAccess.CanRead(folder);
    }

    private async Task<string?> PickFolderToAllowAsync(string folder)
    {
        var picked = await _window.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            // NOTE: the macOS folder picker shows the title as its message, so it says why the folder is asked for.
            Title = Loc.F(nameof(Strings.Picker_AllowFolder), FolderName(folder)),
            SuggestedStartLocation = await _window.StorageProvider.TryGetFolderFromPathAsync(folder),
        });
        return picked is [var chosen, ..] ? chosen.TryGetLocalPath() : null;
    }

    /// <summary>Opens a linked Markdown file once its folder is allowed.</summary>
    private async Task OpenOnceAllowedAsync(string path, string folder, bool preview)
    {
        if (await AllowFolderAsync(folder) && File.Exists(path))
        {
            await _window.OpenFileHereAsync(path, preview);
        }
    }

    /// <summary>Whether the file beside the document can be read now, or waits until its folder is allowed.</summary>
    private bool CanReadBeside(string path) =>
        Path.GetDirectoryName(path) is not { } folder || _appSession.FolderAccess.CanRead(folder);

    /// <summary>The folders of the local images held back, which wait until the user allows them.</summary>
    private IEnumerable<string> FoldersNeeded() =>
        _viewer.HeldBackImages
            .Where(u => u.IsFile)
            .Select(u => LocalFile.TryGetPath(u, out var path) ? Path.GetDirectoryName(path) : null)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal);

    private Border CreateAccessBar()
    {
        _accessBarText = new TextBlock { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        var allow = LocBindings.Bind(new Button { VerticalAlignment = VerticalAlignment.Center }, ContentControl.ContentProperty, nameof(Strings.Access_Allow));
        allow.Click += (_, _) => _ = AllowHeldBackFolderAsync();
        var icon = new IconGlyph(AppIcons.Image, 16) { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, AppTheme.Space2, 0) };
        TextElement.SetForeground(icon, AppTheme.AccentForeground);
        DockPanel.SetDock(icon, Dock.Left);
        DockPanel.SetDock(allow, Dock.Right);
        _accessBar = AppTheme.Bind(
            new Border
            {
                IsVisible = false,
                Padding = new Thickness(AppTheme.Space3, AppTheme.Space2),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = new DockPanel { Children = { icon, allow, _accessBarText } },
            },
            Border.BackgroundProperty,
            AppTheme.PanelBackground);
        AppTheme.Bind(_accessBar, Border.BorderBrushProperty, AppTheme.Divider);
        ChooseFolderToAllow = PickFolderToAllowAsync;
        _viewer.HeldBackImagesChanged += (_, _) => UpdateAccessBar();
        Loc.Follow(this, UpdateAccessBar);
        return _accessBar;
    }

    /// <summary>Shows the bar while local images wait for their folder, naming the folder.</summary>
    private void UpdateAccessBar()
    {
        var folder = FoldersNeeded().FirstOrDefault();
        _accessBar.IsVisible = folder is not null;
        if (folder is not null)
        {
            _accessBarText.Text = Loc.F(nameof(Strings.Access_Needed), FolderName(folder));
        }
    }

    private static string FolderName(string folder) => Path.GetFileName(Path.TrimEndingDirectorySeparator(folder)) is { Length: > 0 } name ? name : folder;
}
