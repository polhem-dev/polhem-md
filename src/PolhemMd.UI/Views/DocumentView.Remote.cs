using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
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
internal sealed partial class DocumentView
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

    /// <summary>What the bar says, which names the sites the held back images are asked from; for tests.</summary>
    internal string? ImagesBarText => _imagesBarText.Text;

    /// <summary>
    /// Reads the document at <paramref name="address"/> and shows it, read-only, in Read. A document that cannot be read
    /// is said so in a message, unless <paramref name="quiet"/> is set.
    /// </summary>
    public async Task LoadAddressAsync(Uri address, bool quiet = false)
    {
        string text;
        // A download takes a moment, so the preview says what is on its way until it arrives or fails.
        _loadingBarText.Text = Loc.F(nameof(Strings.Remote_Loading), address);
        _loadingBar.IsVisible = true;
        try
        {
            text = await RemoteDocumentLoader.LoadAsync(_appSession.Http, address, CancellationToken.None);
        }
        catch (RemoteDocumentException ex)
        {
            _loadingBar.IsVisible = false;
            if (quiet)
            {
                return;
            }
            var message = Loc.F(nameof(Strings.Remote_CannotOpen), address, ex.Message);
            if (GitHubFile.TryParse(address, out _))
            {
                // A file in a private repository is not read from its address; it opens from its repository, which the
                // user signs in to GitHub for.
                message += "\n\n" + Loc.T(nameof(Strings.GitHub_RemoteHint));
            }
            await _window.ShowMessageAsync( Loc.T(nameof(Strings.Dialog_CannotOpenTitle)), message, Loc.T(nameof(Strings.Action_OK)));
            return;
        }
        _loadingBar.IsVisible = false;
        // A document to read opens in Read; the mode new windows open in stays as it was. The preview moves into the
        // reader first, so the document is built where it shows.
        _window.SetMode(DocumentMode.Read, remember: false);
        SetDocument(MarkdownDocument.FromAddress(address, text));
    }

    /// <summary>
    /// Whether an image of a web document loads now: from its own site, from a site the user trusts, or once the user let
    /// them all load. A site is trusted by the address the image is asked for at, the one the bar names.
    /// </summary>
    private bool AllowsImage(Uri image, Uri document) =>
        _imagesAllowed || _appSession.Settings.LoadRemoteImages || RemoteAddress.IsSameOrigin(image, document)
        || ImageSites.Allows(_appSession.Settings.TrustedImageSites, RequestedAddress(image), document);

    /// <summary>Lets the images held back load, as the bar's button does.</summary>
    internal void LoadHeldBackImages()
    {
        _imagesAllowed = true;
        _viewer.ReloadHeldBackImages();
        UpdateImagesBar();
    }

    /// <summary>
    /// Trusts the sites the bar names, so their images load at once in every document from the web, and lets the images
    /// held back load, as the bar's second button does.
    /// </summary>
    internal void TrustHeldBackImageSites()
    {
        if (ImageSites.Add(_appSession.Settings.TrustedImageSites, HeldBackSites()))
        {
            _appSession.SaveSettings();
        }
        _viewer.ReloadHeldBackImages();
        UpdateImagesBar();
    }

    /// <summary>The hosts the images held back are asked from; local images wait for their folder instead.</summary>
    private List<string> HeldBackSites() =>
        _viewer.HeldBackImages.Where(u => !u.IsFile).Select(u => RequestedAddress(u).Host).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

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
        var load = LocBindings.Bind(new Button { VerticalAlignment = VerticalAlignment.Center }, ContentControl.ContentProperty, nameof(Strings.Images_Load));
        load.Click += (_, _) => LoadHeldBackImages();
        var trust = LocBindings.Bind(new Button { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, AppTheme.Space2, 0) }, ContentControl.ContentProperty, nameof(Strings.Images_Trust));
        trust.Click += (_, _) => TrustHeldBackImageSites();
        var icon = new IconGlyph(AppIcons.Image, 16) { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, AppTheme.Space2, 0) };
        TextElement.SetForeground(icon, AppTheme.AccentForeground);
        DockPanel.SetDock(icon, Dock.Left);
        DockPanel.SetDock(load, Dock.Right);
        DockPanel.SetDock(trust, Dock.Right);
        _imagesBar = AppTheme.Bind(
            new Border
            {
                IsVisible = false,
                Padding = new Thickness(AppTheme.Space3, AppTheme.Space2),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = new DockPanel { Children = { icon, load, trust, _imagesBarText } },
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
        var sites = HeldBackSites();
        _imagesBar.IsVisible = sites.Count > 0;
        if (sites.Count > 0)
        {
            _imagesBarText.Text = Loc.F(nameof(Strings.Images_HeldBack), string.Join(", ", sites));
        }
    }
}
