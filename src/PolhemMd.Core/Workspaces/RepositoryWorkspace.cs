using PolhemMd.Documents;
using PolhemMd.GitHub;

namespace PolhemMd.Workspaces;

/// <summary>A branch of a GitHub repository, open as a window's workspace.</summary>
/// <param name="Repository">The repository.</param>
/// <param name="Branch">The branch whose files are listed.</param>
internal sealed record RepositoryWorkspace(GitHubRepository Repository, string Branch) : Workspace
{
    public override string Name => Repository.FullName;

    public override string Title => $"{Repository.FullName} ({Branch})";

    /// <summary>Whether the GitHub file is in the repository, on the branch listed.</summary>
    public bool ContainsFile(GitHubFile file) =>
        IsRepository(file) && string.Equals(file.Branch, Branch, StringComparison.Ordinal);

    /// <summary>Whether the GitHub file is in the repository, on whichever branch.</summary>
    public bool IsRepository(GitHubFile file) =>
        string.Equals(file.Owner, Repository.Owner, StringComparison.OrdinalIgnoreCase)
            && string.Equals(file.Repository, Repository.Name, StringComparison.OrdinalIgnoreCase);

    public override bool Contains(MarkdownDocument document) => document.GitHub?.File is { } file && ContainsFile(file);

    public override bool IsSamePlace(Workspace? other) =>
        other is RepositoryWorkspace repository
            && string.Equals(repository.Repository.FullName, Repository.FullName, StringComparison.OrdinalIgnoreCase);
}
