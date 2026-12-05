using Avalonia;
using PolhemMd.GitHub;

namespace PolhemMd.Views;

/// <summary>
/// A place in a tab's history: the document, by its file, its GitHub file or its web address, and where the editor and
/// the preview were scrolled to.
/// </summary>
/// <param name="Path">The document's file on this computer, or <see langword="null"/>.</param>
/// <param name="GitHubFile">The document's file on GitHub, or <see langword="null"/>.</param>
/// <param name="Address">The document's web address, or <see langword="null"/>.</param>
/// <param name="EditorOffset">The offset in the text of the editor's first visible line.</param>
/// <param name="PreviewOffset">How far the preview was scrolled, beside the editor or alone.</param>
internal sealed record NavigationEntry(string? Path, GitHubFile? GitHubFile, Uri? Address, int EditorOffset, Vector PreviewOffset)
{
    /// <summary>Whether this entry and <paramref name="other"/> are the same document, wherever each was scrolled to.</summary>
    public bool IsSameDocument(NavigationEntry other) =>
        (Path is { } path ? other.Path is { } otherPath && AppSession.PathsEqual(path, otherPath) : other.Path is null)
        && GitHubFile == other.GitHubFile
        && Address == other.Address;
}
