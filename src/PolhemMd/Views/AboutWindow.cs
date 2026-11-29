using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>The app's name, version, and the packages it is built with.</summary>
internal static class AboutWindow
{
    public static void Show(Window? owner)
    {
        var version = typeof(AboutWindow).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";
        var plus = version.IndexOf('+', StringComparison.Ordinal);
        if (plus >= 0)
        {
            version = version[..plus];
        }

        var window = new Window
        {
            Title = Loc.T(nameof(Strings.MenuItem_About)),
            Width = 380,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            WindowStartupLocation = owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Thickness(AppTheme.Space4 + AppTheme.Space2),
                Spacing = AppTheme.Space2,
                HorizontalAlignment = HorizontalAlignment.Center,
                Children =
                {
                    new Image { Source = AppTheme.AppIcon, Width = 96, Height = 96, HorizontalAlignment = HorizontalAlignment.Center },
                    new TextBlock { Text = "Polhem MD", FontSize = 22, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center },
                    AppTheme.Secondary(new TextBlock { Text = Loc.F(nameof(Strings.About_Version), version), HorizontalAlignment = HorizontalAlignment.Center }),
                    new TextBlock
                    {
                        Margin = new Thickness(0, 8, 0, 0),
                        TextAlignment = TextAlignment.Center,
                        TextWrapping = TextWrapping.Wrap,
                        Inlines =
                        [
                            new Run(Loc.T(nameof(Strings.About_Description))),
                            new LineBreak(),
                            new Run(Loc.T(nameof(Strings.About_License))),
                        ],
                    },
                    AppTheme.Secondary(new TextBlock { Text = "github.com/polhem-dev/polhem-md", HorizontalAlignment = HorizontalAlignment.Center }),
                    NoticesButton(),
                },
            },
        };
        Shortcuts.BindClose(window, escape: true);
        if (owner is not null)
        {
            window.Show(owner);
        }
        else
        {
            window.Show();
        }
    }

    /// <summary>The licenses of the material the app includes, as the file shipped inside it.</summary>
    internal static string Notices()
    {
        using var stream = typeof(AboutWindow).Assembly.GetManifestResourceStream("THIRD-PARTY-NOTICES.md")
            ?? throw new InvalidOperationException("The third-party notices are missing from the app.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static Button NoticesButton()
    {
        var button = new Button { Content = Loc.T(nameof(Strings.About_Notices)), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, AppTheme.Space2, 0, 0) };
        button.Click += (_, _) =>
        {
            var owner = TopLevel.GetTopLevel(button) as Window;
            var window = new Window
            {
                Title = Loc.T(nameof(Strings.About_Notices)),
                // Wide enough for the licenses' lines, which keep their breaks in code blocks.
                Width = 760,
                Height = 520,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                // The notices are Markdown, drawn as the preview draws a document.
                Content = new ScrollViewer
                {
                    Content = new Border
                    {
                        Padding = new Thickness(AppTheme.Space4 + AppTheme.Space2),
                        Child = new Polhem.Markdown.Avalonia.MarkdownViewer
                        {
                            Markdown = Notices(),
                            CodeFontFamily = AppFonts.Code,
                            CjkFontFamily = AppFonts.Cjk(Loc.Culture),
                        },
                    },
                    HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
                },
            };
            Shortcuts.BindClose(window, escape: true);
            if (owner is not null)
            {
                window.Show(owner);
            }
            else
            {
                window.Show();
            }
        };
        return button;
    }
}
