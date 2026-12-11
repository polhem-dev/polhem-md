namespace PolhemMd.GitHub;

/// <summary>What became of a submitted change.</summary>
/// <param name="Outcome">Whether, and where, the change was committed.</param>
/// <param name="Content">The file as it is now on the branch the change went to; <see langword="null"/> after a conflict.</param>
/// <param name="Page">The pull request's page, or the page to open it on; <see langword="null"/> otherwise.</param>
/// <param name="WasRefusedDirectly">Whether the branch refused the change, which then went through a pull request.</param>
internal sealed record GitHubSubmitResult(GitHubSubmitOutcome Outcome, GitHubFileContent? Content, Uri? Page, bool WasRefusedDirectly = false);
