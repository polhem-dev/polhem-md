using PolhemMd.Folders;

namespace PolhemMd.Views;

/// <summary>A match chosen in the folder search panel, with the search that found it.</summary>
/// <param name="Path">The file the match is in, or the key of the tab it is in, as <see cref="SearchedTab.Key"/>.</param>
/// <param name="Match">The match.</param>
/// <param name="Query">The text searched for.</param>
/// <param name="MatchCase">Whether the search matched case.</param>
internal sealed record FolderSearchHit(string Path, FolderSearchMatch Match, string Query, bool MatchCase)
{
    /// <summary>The tab the match is in, when the panel searched the open tabs; <see langword="null"/> for a file.</summary>
    public DocumentView? Tab { get; init; }
}
