using PolhemMd.GitHub;

namespace PolhemMd.Views;

/// <summary>A repository picked in the GitHub panel, to list the Markdown files of.</summary>
/// <param name="Repository">The repository.</param>
/// <param name="Branch">The branch to list, or <see langword="null"/> for the repository's default branch.</param>
internal sealed record GitHubRepositoryPick(GitHubRepository Repository, string? Branch);
