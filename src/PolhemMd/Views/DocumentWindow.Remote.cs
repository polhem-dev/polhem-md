using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using PolhemMd.Documents;
using PolhemMd.GitHub;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// Documents read from the web: opening one by its address, showing it to read, and holding back the images it has
/// from other sites until the user lets them load.
/// </summary>
internal sealed partial class DocumentWindow
{
    private Border _loadingBar = null!;
    private TextBlock _loadingBarText = null!;
    private Border _imagesBar = null!;
    private TextBlock _imagesBarText = null!;

    // Whether the user let this document load its images from other sites.
    private bool _imagesAllowed;

    /// <summary>Whether the bar that says a web document is on its way shows; for tests.</summary>
    internal bool ShowsLoadingBar => _loadingBar.IsVisible;

    /// <summary>Whether the bar about images from other sites shows; for tests.</summary>
    internal bool ShowsImagesBar => _imagesBar.IsVisible;

    /// <summary>Asks for a web address and opens the Markdown document there.</summary>
    public async Task OpenAddressAsync()
    {
        var clipboard = Clipboard is { } board ? await Avalonia.Input.Platform.ClipboardExtensions.TryGetTextAsync(board) : null;
        if (await UrlDialog.ShowAsync(this, clipboard) is { } address)
        {
            await _workspace.OpenAddressAsync(address, this);
        }
    }

    /// <summary>Reads the document at <paramref name="address"/> and shows it, read-only, in Preview Only.</summary>
    public async Task LoadAddressAsync(Uri address)
    {
        // A GitHub file opens to edit once the user signed in to GitHub.
        if (await TryLoadGitHubAddressAsync(address))
        {
            return;
        }
        string text;
        // A download takes a moment, so the preview says what is on its way until it arrives or fails.
        _loadingBarText.Text = Loc.F(nameof(Strings.Remote_Loading), address);
        _loadingBar.IsVisible = true;
        try
        {
            text = await RemoteDocumentLoader.LoadAsync(_workspace.Http, address, CancellationToken.None);
        }
        catch (RemoteDocumentException ex)
        {
            _loadingBar.IsVisible = false;
            var message = Loc.F(nameof(Strings.Remote_CannotOpen), address, ex.Message);
            if (GitHubFile.TryParse(address, out var file))
            {
                // A file in a private repository is read only through GitHub's API, after the user signed in.
                if (await MessageDialog.ShowAsync(this, Loc.T(nameof(Strings.Dialog_CannotOpenTitle)), message + "\n\n" + Loc.T(nameof(Strings.GitHub_RemoteHint)), Loc.T(nameof(Strings.GitHub_SignIn)), Loc.T(nameof(Strings.Action_Cancel))) == 0
                    && await GitHubSignInDialog.ShowAsync(this, _workspace.GitHubSession)
                    && await ReadGitHubFileAsync(file) is { } content)
                {
                    await ShowGitHubFileAsync(content);
                }
                return;
            }
            await MessageDialog.ShowAsync(this, Loc.T(nameof(Strings.Dialog_CannotOpenTitle)), message, Loc.T(nameof(Strings.Action_OK)));
            return;
        }
        _loadingBar.IsVisible = false;
        // A document to read opens to read; the user's own view mode for new windows stays as it was. The preview moves
        // into the reader first, so the document is built where it shows.
        SetViewMode(ViewMode.PreviewOnly, remember: false);
        SetDocument(MarkdownDocument.FromAddress(address, text));
    }

    /// <summary>Whether an image of a web document loads now: from its own site, or once the user let them all load.</summary>
    private bool AllowsImage(Uri image, Uri document) =>
        _imagesAllowed || _workspace.Settings.LoadRemoteImages || RemoteAddress.IsSameOrigin(image, document);

    /// <summary>Lets the images held back load, as the bar's button does.</summary>
    internal void LoadHeldBackImages()
    {
        _imagesAllowed = true;
        _viewer.ReloadHeldBackImages();
        UpdateImagesBar();
    }

    private Border CreateLoadingBar()
    {
        _loadingBarText = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        var progress = new ProgressBar { IsIndeterminate = true, Width = 80, MinWidth = 80, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, AppTheme.Space3, 0) };
        DockPanel.SetDock(progress, Dock.Left);
        _loadingBar = AppTheme.Bind(
            new Border
            {
                IsVisible = false,
                Padding = new Thickness(AppTheme.Space3, AppTheme.Space2),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = new DockPanel { Children = { progress, _loadingBarText } },
            },
            Border.BackgroundProperty,
            AppTheme.PanelBackground);
        AppTheme.Bind(_loadingBar, Border.BorderBrushProperty, AppTheme.Divider);
        return _loadingBar;
    }

    private Border CreateImagesBar()
    {
        _imagesBarText = new TextBlock { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        var load = Loc.Bind(new Button { VerticalAlignment = VerticalAlignment.Center }, ContentControl.ContentProperty, nameof(Strings.Images_Load));
        load.Click += (_, _) => LoadHeldBackImages();
        var icon = new IconGlyph(AppIcons.Image, 16) { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, AppTheme.Space2, 0) };
        TextElement.SetForeground(icon, AppTheme.AccentForeground);
        DockPanel.SetDock(icon, Dock.Left);
        DockPanel.SetDock(load, Dock.Right);
        _imagesBar = AppTheme.Bind(
            new Border
            {
                IsVisible = false,
                Padding = new Thickness(AppTheme.Space3, AppTheme.Space2),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = new DockPanel { Children = { icon, load, _imagesBarText } },
            },
            Border.BackgroundProperty,
            AppTheme.PanelBackground);
        AppTheme.Bind(_imagesBar, Border.BorderBrushProperty, AppTheme.Divider);
        _viewer.HeldBackImagesChanged += (_, _) => UpdateImagesBar();
        Loc.Follow(this, UpdateImagesBar);
        return _imagesBar;
    }

    /// <summary>Shows the bar while images from other sites are held back, naming the sites they would come from.</summary>
    private void UpdateImagesBar()
    {
        // Local images held back wait for their folder, which the access bar asks for.
        var held = _viewer.HeldBackImages.Where(u => !u.IsFile).ToList();
        _imagesBar.IsVisible = held.Count > 0;
        if (held.Count > 0)
        {
            var sites = string.Join(", ", held.Select(u => u.Host).Distinct(StringComparer.OrdinalIgnoreCase));
            _imagesBarText.Text = Loc.F(nameof(Strings.Images_HeldBack), sites);
        }
    }

    /// <summary>Opens a web address or a Markdown file dropped on the window.</summary>
    private void AcceptDrops()
    {
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, (_, e) =>
        {
            e.DragEffects = DroppedAddress(e.DataTransfer) is not null || DroppedFiles(e.DataTransfer).Any() ? DragDropEffects.Copy : DragDropEffects.None;
        });
        AddHandler(DragDrop.DropEvent, (_, e) =>
        {
            if (OpenDropped(e.DataTransfer) is { } opening)
            {
                e.Handled = true;
                _ = opening;
            }
        });
    }

    /// <summary>
    /// Opens what was dropped: a web address, or else the Markdown files. Returns <see langword="null"/> when there is
    /// neither.
    /// </summary>
    internal Task? OpenDropped(IDataTransfer data)
    {
        if (DroppedAddress(data) is { } address)
        {
            return _workspace.OpenAddressAsync(address, this);
        }
        var files = DroppedFiles(data).ToList();
        return files.Count == 0 ? null : Task.WhenAll(files.Select(path => _workspace.OpenFileAsync(path, this)));
    }

    private static Uri? DroppedAddress(IDataTransfer data) =>
        RemoteAddress.TryParse(data.TryGetText(), out var address) ? address : null;

    private static IEnumerable<string> DroppedFiles(IDataTransfer data) =>
        (data.TryGetFiles() ?? []).Select(f => f.TryGetLocalPath()).OfType<string>().Where(DocumentFile.IsMarkdownFile);
}
