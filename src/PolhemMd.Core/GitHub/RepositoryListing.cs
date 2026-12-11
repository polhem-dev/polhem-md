namespace PolhemMd.GitHub;

/// <summary>What a workspace lists of a GitHub repository: one branch's Markdown files, with the branches to switch to.</summary>
/// <param name="Repository">The repository, with its default branch.</param>
/// <param name="Branch">The branch listed.</param>
/// <param name="Branches">The repository's branches.</param>
/// <param name="Paths">The Markdown files of <paramref name="Branch"/>, by path in the repository.</param>
/// <param name="Truncated">Whether GitHub listed only part of a very large repository.</param>
internal sealed record RepositoryListing(
    GitHubRepository Repository,
    string Branch,
    IReadOnlyList<string> Branches,
    IReadOnlyList<string> Paths,
    bool Truncated)
{
    /// <summary>
    /// Asks GitHub for the repository, its default branch when it is not known, its branches and the Markdown files of
    /// <paramref name="branch"/>: its default branch when none is given, or when the one given is gone since.
    /// </summary>
    /// <exception cref="GitHubException">GitHub could not be asked, or does not let the app read the repository.</exception>
    public static async Task<RepositoryListing> ReadAsync(GitHubClient client, GitHubRepository repository, string? branch, CancellationToken cancellationToken)
    {
        var shown = repository.DefaultBranch is null ? await client.RepositoryAsync(repository.Owner, repository.Name, cancellationToken) : repository;
        var listed = branch ?? shown.DefaultBranch ?? "main";
        var branches = await client.BranchesAsync(shown.Owner, shown.Name, cancellationToken);
        if (!branches.Contains(listed, StringComparer.Ordinal) && branches.Count > 0)
        {
            // A branch remembered from before may be gone since.
            listed = shown.DefaultBranch is { } fallback && branches.Contains(fallback, StringComparer.Ordinal) ? fallback : branches[0];
        }
        var head = await client.BranchHeadAsync(shown.Owner, shown.Name, listed, cancellationToken);
        var (paths, truncated) = await client.MarkdownPathsAsync(shown.Owner, shown.Name, head, cancellationToken);
        return new RepositoryListing(shown, listed, branches, paths, truncated);
    }
}
