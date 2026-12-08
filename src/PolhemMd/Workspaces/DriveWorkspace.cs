using PolhemMd.Documents;

namespace PolhemMd.Workspaces;

/// <summary>A folder on Google Drive, open as a window's workspace (polhem-dev/polhem-md#159).</summary>
/// <param name="FolderId">The folder's ID, which stays the same when it is renamed or moved on Drive.</param>
/// <param name="FolderName">The folder's name, as Drive last gave it.</param>
internal sealed record DriveWorkspace(string FolderId, string FolderName) : Workspace
{
    /// <summary>
    /// The IDs of the folder and of the subfolders under it the app may reach. A file in another subfolder cannot be told
    /// apart from one outside the folder, as the app may not read where that subfolder is.
    /// </summary>
    public IReadOnlySet<string> Folders { get; init; } = new HashSet<string>(StringComparer.Ordinal) { FolderId };

    public override string Name => FolderName;

    /// <summary>Whether the Drive file is in the folder or a subfolder of it that the app may reach.</summary>
    public bool ContainsFolder(string? folderId) => folderId is not null && (folderId == FolderId || Folders.Contains(folderId));

    public override bool Contains(MarkdownDocument document) => document.Drive?.File is { } file && ContainsFolder(file.Parent);

    public override bool IsSamePlace(Workspace? other) => other is DriveWorkspace drive && drive.FolderId == FolderId;
}
