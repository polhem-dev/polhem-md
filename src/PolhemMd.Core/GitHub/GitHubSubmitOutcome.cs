namespace PolhemMd.GitHub;

/// <summary>What became of a submitted change.</summary>
internal enum GitHubSubmitOutcome
{
    /// <summary>The change was committed to the file's branch.</summary>
    Committed,

    /// <summary>The change was committed to a new branch, and a pull request opened for it.</summary>
    PullRequestOpened,

    /// <summary>
    /// The change was committed to a new branch in the user's fork, but GitHub did not let the app open the pull request;
    /// the user opens it on GitHub's page for it.
    /// </summary>
    PullRequestToOpen,

    /// <summary>The file changed on GitHub since it was read, so the change was not committed.</summary>
    Conflict,
}
