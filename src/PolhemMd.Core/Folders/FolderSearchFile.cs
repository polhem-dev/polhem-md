namespace PolhemMd.Folders;

/// <summary>The matches a folder search found in one file.</summary>
/// <param name="FullPath">The file.</param>
/// <param name="Matches">The matches, in the order they are in the file.</param>
/// <param name="ReachedLimit">
/// Whether the search stopped at <see cref="FolderSearch.MaxMatches"/> in or after this file, so there may be more.
/// </param>
internal sealed record FolderSearchFile(string FullPath, IReadOnlyList<FolderSearchMatch> Matches, bool ReachedLimit);
