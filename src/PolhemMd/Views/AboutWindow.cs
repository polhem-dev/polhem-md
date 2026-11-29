using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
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
            Title = "About Polhem MD",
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
                    AppTheme.Secondary(new TextBlock { Text = $"Version {version}", HorizontalAlignment = HorizontalAlignment.Center }),
                    new TextBlock
                    {
                        Margin = new Thickness(0, 8, 0, 0),
                        TextAlignment = TextAlignment.Center,
                        TextWrapping = TextWrapping.Wrap,
                        Inlines =
                        [
                            new Run("A Markdown editor built with Polhem.Markdown and Polhem.Chat."),
                            new LineBreak(),
                            new Run("Free and open source under the MIT License."),
                        ],
                    },
                    AppTheme.Secondary(new TextBlock { Text = "github.com/polhem-dev/polhem-md", HorizontalAlignment = HorizontalAlignment.Center }),
                    NoticesButton(),
                },
            },
        };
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
        var button = new Button { Content = "Third-Party Notices", HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, AppTheme.Space2, 0, 0) };
        button.Click += (_, _) =>
        {
            var owner = TopLevel.GetTopLevel(button) as Window;
            var window = new Window
            {
                Title = "Third-Party Notices",
                Width = 600,
                Height = 520,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Content = new ScrollViewer
                {
                    Content = new SelectableTextBlock
                    {
                        Text = Notices(),
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(AppTheme.Space4),
                        FontSize = 12,
                    },
                },
            };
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
