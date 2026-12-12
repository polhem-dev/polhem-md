using System.Text.Json.Serialization;
using PolhemMd.GitHub;
using PolhemMd.Workspaces;

namespace PolhemMd.Settings;

/// <summary>
/// A window's workspace as the settings keep it: for a window open when the app quit, and in the list of workspaces
/// opened lately. A folder has <see cref="Folder"/>; a Drive folder has <see cref="DriveFolderId"/>; a folder handed
/// over without a path has <see cref="StoredFolderBookmark"/>; a GitHub repository has <see cref="Owner"/>,
/// <see cref="Repository"/> and <see cref="Branch"/>.
/// </summary>
internal sealed class SavedWorkspace
{
    /// <summary>The folder's full path.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Folder { get; set; }

    /// <summary>
    /// The bookmark of <see cref="Folder"/> on macOS, which finds it after it is moved or renamed, and lets a sandboxed
    /// app read it again in a later run; <see langword="null"/> elsewhere.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Bookmark { get; set; }

    /// <summary>
    /// The bookmark of a folder the system handed the app without a path, which opens it again; or
    /// <see langword="null"/> for any other workspace.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StoredFolderBookmark { get; set; }

    /// <summary>That folder's name when it was last opened.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StoredFolderName { get; set; }

    /// <summary>The ID of the Google Drive folder, which finds it after it is renamed or moved.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DriveFolderId { get; set; }

    /// <summary>The Drive folder's name, as Drive gave it when the folder was last opened.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DriveFolderName { get; set; }

    /// <summary>The account or organization that owns the repository.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Owner { get; set; }

    /// <summary>The repository's name.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Repository { get; set; }

    /// <summary>The branch last listed.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Branch { get; set; }

    /// <summary>Whether <see cref="Branch"/> is the repository's default branch, which a recent workspace's name then leaves out.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool OnDefaultBranch { get; set; }

    /// <summary>The repository's full name, such as <c>octo/notes</c>, or <see langword="null"/> for a folder.</summary>
    [JsonIgnore]
    public string? FullName => Owner is not null && Repository is not null ? $"{Owner}/{Repository}" : null;

    /// <summary>Whether the other is the same folder, the same Drive folder, or the same repository whatever its branch.</summary>
    public bool IsSamePlace(SavedWorkspace other)
    {
        if (DriveFolderId is not null || other.DriveFolderId is not null)
        {
            return string.Equals(DriveFolderId, other.DriveFolderId, StringComparison.Ordinal);
        }
        if (StoredFolderBookmark is not null || other.StoredFolderBookmark is not null)
        {
            return string.Equals(StoredFolderBookmark, other.StoredFolderBookmark, StringComparison.Ordinal);
        }
        return Folder is not null && other.Folder is not null
            ? FilePaths.AreEqual(Path.TrimEndingDirectorySeparator(Folder), Path.TrimEndingDirectorySeparator(other.Folder))
            : FullName is { } name && string.Equals(name, other.FullName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The workspace as the settings keep it, or <see langword="null"/> for none.</summary>
    public static SavedWorkspace? From(Workspace? workspace) => workspace switch
    {
        FolderWorkspace folder => new SavedWorkspace { Folder = folder.Folder },
        DriveWorkspace drive => new SavedWorkspace { DriveFolderId = drive.FolderId, DriveFolderName = drive.FolderName },
        // A folder the system keeps no bookmark of could not be opened again, so it is not kept.
        StoredFolderWorkspace { Folder.Bookmark: { } bookmark } stored => new SavedWorkspace { StoredFolderBookmark = bookmark, StoredFolderName = stored.Folder.Name },
        RepositoryWorkspace repository => new SavedWorkspace
        {
            Owner = repository.Repository.Owner,
            Repository = repository.Repository.Name,
            Branch = repository.Branch,
            OnDefaultBranch = string.Equals(repository.Repository.DefaultBranch, repository.Branch, StringComparison.Ordinal),
        },
        _ => null,
    };

    /// <summary>The repository, or <see langword="null"/> for a folder; its default branch is asked of GitHub when opened.</summary>
    public GitHubRepository? ToRepository() =>
        Owner is not null && Repository is not null ? new GitHubRepository(Owner, Repository, null) : null;
}
