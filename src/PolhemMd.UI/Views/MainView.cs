using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The root of the single-view UI for phones and the browser: a stack of pages, <see cref="HomePage"/> first, with
/// dialogs shown over them. It has the place a document window has on the desktop.
/// </summary>
internal sealed partial class MainView : UserControl, IDialogHost
{
    private readonly NavigationPage _pages = new();
    private readonly OverlayLayer _overlay = new();
    private readonly AppSessionBase _appSession;

    public MainView(AppSessionBase appSession)
    {
        _appSession = appSession;
        Home = new HomePage(this, appSession);
        _ = _pages.PushAsync(Home);
        Content = new Panel { Children = { _pages, _overlay } };
        SizeChanged += (_, e) => OnWidthChanged(wasWide: e.PreviousSize.Width >= WideWidth);
        // The bar's back button names itself in English, again on each move; it says it in the interface language
        // instead.
        Button? back = null;
        void NameBack()
        {
            if (back is not null)
            {
                AutomationProperties.SetName(back, Loc.T(nameof(Strings.MenuItem_Back)));
                ToolTip.SetTip(back, Loc.T(nameof(Strings.MenuItem_Back)));
            }
        }
        _pages.TemplateApplied += (_, e) =>
        {
            back = e.NameScope.Find<Button>("PART_BackButton");
            if (back is not null)
            {
                LookLikeIconButton(back);
            }
            NameBack();
        };
        _pages.Pushed += (_, _) => NameBack();
        _pages.Popped += (_, _) => NameBack();
        _pages.PoppedToRoot += (_, _) => NameBack();
    }

    /// <summary>
    /// Makes the bar's back button, which comes with the theme's own arrow, look like the icon buttons at the other end
    /// of the bar: the same arrow of <see cref="AppIcons"/>, size, color and inset from the edge of the screen.
    /// </summary>
    private static void LookLikeIconButton(Button back)
    {
        IconButtonLook.ApplyLook(back, AppIcons.ArrowLeft);
        back.VerticalAlignment = VerticalAlignment.Center;
        back.Margin = new Avalonia.Thickness(AppTheme.Space2, 0, 0, 0);
        // The theme colors the arrow like the bar's title; the buttons at the other end take a button's text color.
        back.Bind(ForegroundProperty, back.GetResourceObservable("ButtonForeground"));
    }

    /// <summary>
    /// Listens for Escape on the whole window or browser page, since a key goes to the top level when nothing has the
    /// focus.
    /// </summary>
    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        TopLevel.GetTopLevel(this)?.AddHandler(KeyDownEvent, OnKeyDown);
    }

    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        TopLevel.GetTopLevel(this)?.RemoveHandler(KeyDownEvent, OnKeyDown);
        base.OnDetachedFromVisualTree(e);
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        // A dialog takes Escape first, to close itself.
        if (e.Key == Key.Escape && !e.Handled && !_overlay.IsShowing && _pages.CanGoBack)
        {
            _ = _pages.PopAsync();
            e.Handled = true;
        }
    }

    /// <summary>The first page.</summary>
    internal HomePage Home { get; }

    /// <summary>The pages, the one showing last.</summary>
    internal NavigationPage Pages => _pages;

    /// <summary>Where the dialogs show.</summary>
    internal OverlayLayer Overlay => _overlay;

    /// <inheritdoc/>
    public ILauncher Launcher => TopLevel.GetTopLevel(this)?.Launcher ?? throw new InvalidOperationException("The main view is not shown.");

    /// <inheritdoc/>
    public Task<TResult> ShowAsync<TResult>(DialogForm<TResult> form) => _overlay.ShowAsync(form);

    /// <summary>
    /// Puts <paramref name="bar"/> at the right of the page's top bar, a little in from the edge of the screen, where a
    /// phone's rounded corners would otherwise cut into the last button.
    /// </summary>
    internal static void SetCommandBar(Page page, Control bar)
    {
        bar.Margin = new Avalonia.Thickness(0, 0, AppTheme.Space2, 0);
        NavigationPage.SetTopCommandBar(page, bar);
    }

    /// <summary>The title of a page, in the top bar, set like the titles of the desktop's dialogs.</summary>
    internal static TextBlock PageTitle(string text) =>
        new() { Text = text, FontSize = 15, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };

    /// <summary>Opens the settings, and the page of one kind of them when <paramref name="page"/> is given.</summary>
    internal Task ShowSettingsAsync(SettingsPage? page = null) => OpenSettingsAsync(page);

    /// <summary>Opens the settings at a service's card on the Connections page, where it is connected again.</summary>
    internal async Task ShowConnectionAsync(ConnectionService service)
    {
        var settings = await OpenSettingsAsync(SettingsPage.Connections);
        settings.Editor.Connections.Open(service);
    }

    private async Task<AppSettingsPage> OpenSettingsAsync(SettingsPage? page)
    {
        var settings = new AppSettingsPage(this, _appSession);
        await _pages.PushAsync(settings);
        if (page is { } kind)
        {
            await settings.OpenAsync(kind);
        }
        return settings;
    }
}
