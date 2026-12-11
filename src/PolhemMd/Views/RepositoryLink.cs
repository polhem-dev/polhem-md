using Avalonia.Controls;
using Avalonia.Layout;

namespace PolhemMd.Views;

/// <summary>The link to the project's repository shown in the About window and on the welcome page.</summary>
internal static class RepositoryLink
{
    /// <summary>A link to the repository that opens it in the browser, written without its scheme.</summary>
    public static HyperlinkButton Create() => new()
    {
        Content = ProjectLinks.Repository.Host + ProjectLinks.Repository.AbsolutePath,
        NavigateUri = ProjectLinks.Repository,
        HorizontalAlignment = HorizontalAlignment.Center,
        FontSize = 12,
    };
}
