using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>The web address of a document opened from one, at the left of the status bar, opening it in the browser.</summary>
internal sealed partial class DocumentWorkbench
{
    private Button _webAddress = null!;
    private TextBlock _webAddressText = null!;

    /// <summary>The web address the status bar shows, or <see langword="null"/> when it shows none; for tests.</summary>
    internal string? WebAddressText => _webAddress.IsVisible ? _webAddressText.Text : null;

    /// <summary>Opens the web address the status bar shows in the browser, as clicking it does; for tests.</summary>
    internal Task OpenWebAddressAsync() =>
        WebAddressOf(_active) is { } address ? Launcher.LaunchUriAsync(address) : Task.CompletedTask;

    /// <summary>
    /// The web address of a document opened from one: the page that shows its file for a GitHub, GitLab or gist file,
    /// which the document is read raw from. A GitHub file opened from a repository has one too, but the status bar
    /// names its repository instead.
    /// </summary>
    private static Uri? WebAddressOf(DocumentView view) =>
        view.Document is { Address: { } address, GitHub: null } ? Documents.RemoteAddress.ToPage(address) : null;

    private void CreateWebAddressControl()
    {
        _webAddressText = AppTheme.Secondary(new TextBlock { FontSize = 11, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        var glyph = AppTheme.Bind(new IconGlyph(AppIcons.Globe, 12) { VerticalAlignment = VerticalAlignment.Center }, TextElement.ForegroundProperty, AppTheme.SecondaryText);
        var content = new DockPanel { Children = { glyph, _webAddressText } };
        DockPanel.SetDock(glyph, Dock.Left);
        glyph.Margin = new Thickness(0, 0, AppTheme.Space1, 0);
        _webAddress = new Button
        {
            IsVisible = false,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(AppTheme.Space1, 0),
            Margin = new Thickness(-AppTheme.Space1, 0, AppTheme.Space3, 0),
            MaxWidth = 480,
            VerticalAlignment = VerticalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = content,
        };
        _webAddress.Click += (_, _) => _ = OpenWebAddressAsync();
    }

    private void UpdateWebAddress()
    {
        var address = WebAddressOf(_active);
        _webAddress.IsVisible = address is not null;
        _webAddressText.Text = address?.ToString();
        var tip = address is null ? null : Loc.F(nameof(Strings.Status_OpenInBrowser), address);
        ToolTip.SetTip(_webAddress, tip);
        Avalonia.Automation.AutomationProperties.SetName(_webAddress, tip);
    }
}
