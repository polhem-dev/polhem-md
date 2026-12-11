using Avalonia.Media;

namespace PolhemMd.Views;

/// <summary>A tab as the search panel searches it in <see cref="SearchScope.OpenTabs"/>, with what its results show.</summary>
/// <param name="View">The tab.</param>
/// <param name="Key">What names the tab in the results, unique in the window.</param>
/// <param name="Name">The document's name.</param>
/// <param name="Icon">Where the document is from: a file, GitHub, another branch, or the web.</param>
/// <param name="Detail">The branch, folder or host shown after the name, if any.</param>
/// <param name="Draft">Whether the tab holds changes to a GitHub file not yet submitted.</param>
/// <param name="Tip">Where the document is, in full.</param>
/// <param name="Text">The tab's text, changes not yet saved included.</param>
internal sealed record SearchedTab(DocumentView View, string Key, string Name, Geometry Icon, string? Detail, bool Draft, string? Tip, string Text);
