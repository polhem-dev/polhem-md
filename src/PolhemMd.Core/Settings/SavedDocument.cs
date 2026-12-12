using System.Text.Json.Serialization;
using PolhemMd.Documents;
using PolhemMd.GitHub;

namespace PolhemMd.Settings;

/// <summary>
/// A document kept in the settings to open again: by its file on this computer, its GitHub file or its web address,
/// whichever one of them it has.
/// </summary>
internal abstract class SavedDocument
{
    /// <summary>The document's file on this computer, or <see langword="null"/>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Path { get; set; }

    /// <summary>
    /// The bookmark of <see cref="Path"/> on macOS, which finds the file after it is moved or renamed, and lets a
    /// sandboxed app read it again in a later run; <see langword="null"/> elsewhere.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Bookmark { get; set; }

    /// <summary>The owner of the document's GitHub repository, or <see langword="null"/> for a document not from GitHub.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? GitHubOwner { get; set; }

    /// <summary>The name of the document's GitHub repository.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? GitHubRepository { get; set; }

    /// <summary>The branch the document's GitHub file is on.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? GitHubBranch { get; set; }

    /// <summary>The path of the document's file in its GitHub repository.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? GitHubPath { get; set; }

    /// <summary>The ID of the document's Google Drive file, or <see langword="null"/> for a document not from Drive.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DriveFileId { get; set; }

    /// <summary>The name of the document's Google Drive file when it was last opened, which the menu shows it by.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DriveFileName { get; set; }

    /// <summary>
    /// The bookmark of the document's file that the system handed the app without a path, which opens it again; or
    /// <see langword="null"/> for any other document.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StoredBookmark { get; set; }

    /// <summary>The name of that file when it was last opened, which the menu shows it by.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StoredName { get; set; }

    /// <summary>The document's web address, or <see langword="null"/>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Uri? Address { get; set; }

    /// <summary>The document's GitHub file, or <see langword="null"/> when it has none.</summary>
    [JsonIgnore]
    public GitHubFile? GitHubFile
    {
        get => (GitHubOwner, GitHubRepository, GitHubBranch, GitHubPath) is ({ } owner, { } repository, { } branch, { } path)
            ? new GitHubFile(owner, repository, branch, path)
            : null;
        set => (GitHubOwner, GitHubRepository, GitHubBranch, GitHubPath) = (value?.Owner, value?.Repository, value?.Branch, value?.Path);
    }

    /// <summary>
    /// Takes the document's place: its GitHub or Google Drive file, or else its file, or else its web address. Returns
    /// <see langword="false"/> for a new document never saved, which has none, and for a file the system handed the
    /// app without a bookmark, which could not be found again.
    /// </summary>
    public bool TrySetPlace(MarkdownDocument document)
    {
        if (document.GitHub is { } gitHub)
        {
            GitHubFile = gitHub.File;
        }
        else if (document.Drive is { } drive)
        {
            DriveFileId = drive.File.Id;
            DriveFileName = drive.File.Name;
        }
        else if (document.Stored is { } stored)
        {
            if (stored.Bookmark is not { } bookmark)
            {
                return false;
            }
            StoredBookmark = bookmark;
            StoredName = stored.Name;
        }
        else if (document.Path is { } path)
        {
            Path = path;
        }
        else if (document.Address is { } address)
        {
            Address = address;
        }
        else
        {
            return false;
        }
        return true;
    }

    /// <summary>
    /// Whether the two name the same document: the same file, compared as the file system compares paths; the same
    /// GitHub file, with the owner and repository compared ignoring case as GitHub does; the same Google Drive file, by
    /// its ID; the same file handed without a path, by its bookmark; or the same web address.
    /// </summary>
    public bool IsSamePlace(SavedDocument other)
    {
        if (DriveFileId is { } id)
        {
            return string.Equals(id, other.DriveFileId, StringComparison.Ordinal);
        }
        if (other.DriveFileId is not null)
        {
            return false;
        }
        if (StoredBookmark is { } bookmark)
        {
            return string.Equals(bookmark, other.StoredBookmark, StringComparison.Ordinal);
        }
        if (other.StoredBookmark is not null)
        {
            return false;
        }
        if (GitHubFile is { } file)
        {
            return other.GitHubFile is { } otherFile
                && string.Equals(file.Owner, otherFile.Owner, StringComparison.OrdinalIgnoreCase)
                && string.Equals(file.Repository, otherFile.Repository, StringComparison.OrdinalIgnoreCase)
                && string.Equals(file.Branch, otherFile.Branch, StringComparison.Ordinal)
                && string.Equals(file.Path, otherFile.Path, StringComparison.Ordinal);
        }
        if (Path is { } path)
        {
            return other.GitHubFile is null && other.Path is { } otherPath && FilePaths.AreEqual(path, otherPath);
        }
        return other.GitHubFile is null && other.Path is null && Address is { } address && address == other.Address;
    }
}
