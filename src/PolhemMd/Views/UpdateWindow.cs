using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Localization;
using PolhemMd.Theme;
using PolhemMd.Updates;

namespace PolhemMd.Views;

/// <summary>
/// What a check for a new version found: the newer version with what changed in it, that the app is up to date, or
/// why the check failed. One such window is open at a time.
/// </summary>
internal static class UpdateWindow
{
    private static Window? s_open;

    /// <summary>The window shown, if any; for tests.</summary>
    internal static Window? Open => s_open;

    /// <summary>
    /// Offers the release: Download opens its page in the browser, Skip This Version stops the daily check from
    /// offering it, and Later leaves it in the status bar.
    /// </summary>
    public static void ShowRelease(Window? owner, AppSession appSession, AppRelease release)
    {
        var window = NewWindow(Loc.T(nameof(Strings.Update_Title)), 520);

        var notes = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = AppTheme.MediumRadius,
            Padding = new Thickness(AppTheme.Space3),
            Child = new ScrollViewer
            {
                MaxHeight = 320,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = new Polhem.Markdown.Avalonia.MarkdownViewer
                {
                    Markdown = ReleaseNotes.For(release.Notes, Loc.LanguageName),
                    CodeFontFamily = AppFonts.Code,
                    CjkFontFamily = AppFonts.Cjk(Loc.Culture),
                },
            },
            IsVisible = !string.IsNullOrWhiteSpace(release.Notes),
        };
        AppTheme.Bind(notes, Border.BorderBrushProperty, AppTheme.Divider);

        var download = Button(nameof(Strings.Update_Download), accent: true);
        download.Click += (_, _) =>
        {
            _ = window.Launcher.LaunchUriAsync(release.Page);
            window.Close();
        };
        var later = Button(nameof(Strings.Update_Later));
        later.Click += (_, _) => window.Close();
        var skip = Button(nameof(Strings.Update_Skip));
        skip.Click += (_, _) =>
        {
            appSession.SkipUpdate(release);
            window.Close();
        };
        var buttons = new DockPanel();
        DockPanel.SetDock(skip, Dock.Left);
        buttons.Children.Add(skip);
        buttons.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = AppTheme.Space2,
            HorizontalAlignment = HorizontalAlignment.Right,
            Children = { download, later },
        });

        window.Content = Layout(
            Loc.F(nameof(Strings.Update_Available), release.Version),
            Loc.F(nameof(Strings.Update_Running), appSession.RunningVersion),
            notes,
            buttons);
        Show(window, owner);
    }

    /// <summary>Says the app is the latest version.</summary>
    public static void ShowUpToDate(Window? owner, Version running) =>
        ShowMessage(owner, Loc.T(nameof(Strings.Update_UpToDate)), Loc.F(nameof(Strings.Update_UpToDateDetail), running));

    /// <summary>Says the check failed, with the reason.</summary>
    public static void ShowFailed(Window? owner, string reason) =>
        ShowMessage(owner, Loc.T(nameof(Strings.Update_Failed)), reason);

    private static void ShowMessage(Window? owner, string title, string message)
    {
        var window = NewWindow(Loc.T(nameof(Strings.Update_Title)), 420);
        var ok = Button(nameof(Strings.Action_OK), accent: true);
        ok.Click += (_, _) => window.Close();
        window.Content = Layout(title, message, null, new StackPanel { HorizontalAlignment = HorizontalAlignment.Right, Children = { ok } });
        Show(window, owner);
    }

    private static Window NewWindow(string title, double width) => new()
    {
        Title = title,
        Width = width,
        SizeToContent = SizeToContent.Height,
        CanResize = false,
        WindowStartupLocation = WindowStartupLocation.CenterScreen,
    };

    private static StackPanel Layout(string heading, string detail, Control? notes, Control buttons)
    {
        var text = new StackPanel
        {
            Spacing = AppTheme.Space2,
            Children =
            {
                new TextBlock { Text = heading, FontWeight = FontWeight.SemiBold, FontSize = 15, TextWrapping = TextWrapping.Wrap },
                AppTheme.Secondary(new TextBlock { Text = detail, TextWrapping = TextWrapping.Wrap }),
            },
        };
        var icon = new Image { Source = AppTheme.AppIcon, Width = 48, Height = 48, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, AppTheme.Space4, 0) };
        var top = new DockPanel();
        DockPanel.SetDock(icon, Dock.Left);
        top.Children.Add(icon);
        top.Children.Add(text);
        var layout = new StackPanel { Margin = new Thickness(AppTheme.Space4 + AppTheme.Space1), Spacing = AppTheme.Space4, Children = { top } };
        if (notes is not null)
        {
            layout.Children.Add(notes);
        }
        layout.Children.Add(buttons);
        return layout;
    }

    private static Button Button(string key, bool accent = false)
    {
        var button = LocBindings.Bind(new Button { MinWidth = 84, HorizontalContentAlignment = HorizontalAlignment.Center, IsDefault = accent }, ContentControl.ContentProperty, key);
        if (accent)
        {
            button.Classes.Add("accent");
        }
        return button;
    }

    /// <summary>Shows the window in place of the one open, over its owner when there is one.</summary>
    private static void Show(Window window, Window? owner)
    {
        s_open?.Close();
        s_open = window;
        window.Closed += (_, _) =>
        {
            if (s_open == window)
            {
                s_open = null;
            }
        };
        Shortcuts.BindClose(window, escape: true);
        if (owner is { IsVisible: true })
        {
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            window.Show(owner);
        }
        else
        {
            window.Show();
        }
    }
}
