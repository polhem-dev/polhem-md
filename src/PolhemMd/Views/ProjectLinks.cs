using System.Diagnostics.CodeAnalysis;
using Avalonia.Controls;
using Avalonia.Layout;

namespace PolhemMd.Views;

/// <summary>Where the project lives, for the welcome and the About window.</summary>
internal static class ProjectLinks
{
    [SuppressMessage("Minor Code Smell", "S1075:URIs should not be hardcoded", Justification = "The project's own address, shown to people as a link.")]
    public static Uri Repository { get; } = new("https://github.com/polhem-dev/polhem-md");

    /// <summary>Where people report a bug or suggest a change.</summary>
    public static Uri Issues { get; } = new(Repository + "/issues");

    /// <summary>A link to the repository that opens it in the browser, written without its scheme.</summary>
    public static HyperlinkButton RepositoryButton() => new()
    {
        Content = Repository.Host + Repository.AbsolutePath,
        NavigateUri = Repository,
        HorizontalAlignment = HorizontalAlignment.Center,
        FontSize = 12,
    };
}
