using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;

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
                Margin = new Thickness(24),
                Spacing = 8,
                HorizontalAlignment = HorizontalAlignment.Center,
                Children =
                {
                    new TextBlock { Text = "Polhem MD", FontSize = 22, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center },
                    new TextBlock { Text = $"Version {version}", Opacity = 0.7, HorizontalAlignment = HorizontalAlignment.Center },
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
                    new TextBlock { Text = "github.com/polhem-dev/polhem-md", Opacity = 0.7, HorizontalAlignment = HorizontalAlignment.Center },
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
}
