namespace PolhemMd.GitHub;

/// <summary>How a change is brought to the file's branch, chosen before the user submits it.</summary>
/// <param name="Direct">Whether the change is committed to the branch itself; otherwise it goes through a pull request.</param>
/// <param name="Fork">For a pull request, whether its branch is made in the user's fork, as the user may not write to the repository.</param>
/// <param name="SuggestedBranch">The name offered for the pull request's branch.</param>
internal sealed record GitHubSubmitPlan(bool Direct, bool Fork, string SuggestedBranch);
