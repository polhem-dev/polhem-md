using PolhemMd.Folders;

namespace PolhemMd.Views;

/// <summary>A match chosen in the folder search panel, with the search that found it.</summary>
/// <param name="Path">The file the match is in.</param>
/// <param name="Match">The match.</param>
/// <param name="Query">The text searched for.</param>
/// <param name="MatchCase">Whether the search matched case.</param>
internal sealed record FolderSearchHit(string Path, FolderSearchMatch Match, string Query, bool MatchCase);
