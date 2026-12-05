using PolhemMd.Documents;

namespace PolhemMd.Workspaces;

/// <summary>A folder on this computer, open as a window's workspace.</summary>
/// <param name="Folder">The folder's full path.</param>
internal sealed record FolderWorkspace(string Folder) : Workspace
{
    public override string Name => System.IO.Path.GetFileName(System.IO.Path.TrimEndingDirectorySeparator(Folder));

    public override string Title => Name;

    /// <summary>Whether the file at <paramref name="path"/> is under the folder, at any depth.</summary>
    public bool ContainsPath(string path)
    {
        var folder = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(Folder));
        var full = System.IO.Path.GetFullPath(path);
        return full.Length > folder.Length
            && full[folder.Length] == System.IO.Path.DirectorySeparatorChar
            && AppSession.PathsEqual(full[..folder.Length], folder);
    }

    public override bool Contains(MarkdownDocument document) => document.Path is { } path && ContainsPath(path);

    public override bool IsSamePlace(Workspace? other) =>
        other is FolderWorkspace folder
            && AppSession.PathsEqual(
                System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(folder.Folder)),
                System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(Folder)));
}
