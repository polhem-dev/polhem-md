namespace PolhemMd.Folders;

/// <summary>A folder or a Markdown file in the sidebar.</summary>
internal sealed record FolderEntry(string Name, string FullPath, bool IsDirectory, IReadOnlyList<FolderEntry> Children);
