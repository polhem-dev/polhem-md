using System.Text.Json.Serialization;
using PolhemMd.GitHub;

namespace PolhemMd.Settings;

/// <summary>
/// A tab open when the app last quit: its document, by the one of its file, its GitHub file or its web address that it
/// had, and whether it showed the preview beside the editor.
/// </summary>
internal sealed class SavedTab
{
    /// <summary>The document's file on this computer, or <see langword="null"/>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Path { get; set; }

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

    /// <summary>The document's web address, or <see langword="null"/>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Uri? Address { get; set; }

    /// <summary>Whether the tab showed the preview beside the editor in Edit.</summary>
    public bool SplitPreview { get; set; } = true;

    /// <summary>The document's GitHub file, or <see langword="null"/> when it has none.</summary>
    [JsonIgnore]
    public GitHubFile? GitHubFile
    {
        get => (GitHubOwner, GitHubRepository, GitHubBranch, GitHubPath) is ({ } owner, { } repository, { } branch, { } path)
            ? new GitHubFile(owner, repository, branch, path)
            : null;
        set => (GitHubOwner, GitHubRepository, GitHubBranch, GitHubPath) = (value?.Owner, value?.Repository, value?.Branch, value?.Path);
    }
}
