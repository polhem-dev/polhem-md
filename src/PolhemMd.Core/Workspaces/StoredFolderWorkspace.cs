using PolhemMd.Documents;
using PolhemMd.Folders;

namespace PolhemMd.Workspaces;

/// <summary>A folder handed over without a path, open as a workspace.</summary>
/// <param name="Folder">The folder.</param>
internal sealed record StoredFolderWorkspace(IStoredFolder Folder) : Workspace
{
    /// <summary>The Markdown files listed in it, by key, which its documents open from.</summary>
    public IReadOnlyDictionary<string, IStoredFile> Files { get; init; } = new Dictionary<string, IStoredFile>(StringComparer.Ordinal);

    public override string Name => Folder.Name;

    public override bool Contains(MarkdownDocument document) => document.Stored is { } file && Files.ContainsKey(file.Key);

    public override bool IsSamePlace(Workspace? other) =>
        other is StoredFolderWorkspace stored && string.Equals(stored.Folder.Key, Folder.Key, StringComparison.Ordinal);
}
