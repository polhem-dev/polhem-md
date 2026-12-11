using PolhemMd.Folders;

namespace PolhemMd.Workspaces;

/// <summary>A workspace with its Markdown files and the folders that hold some, as read when it was opened.</summary>
/// <param name="Workspace">The workspace.</param>
/// <param name="Entries">
/// The top level of its files and folders, folders first and each group by name. Each entry's
/// <see cref="FolderEntry.FullPath"/> is a full path for a folder on this computer, a path in the repository for GitHub
/// and an ID for Google Drive.
/// </param>
internal sealed record WorkspaceListing(Workspace Workspace, IReadOnlyList<FolderEntry> Entries);
