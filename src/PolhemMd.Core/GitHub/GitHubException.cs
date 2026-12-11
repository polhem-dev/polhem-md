namespace PolhemMd.GitHub;

/// <summary>A request to GitHub failed; <see cref="Failure"/> says why, and the message says it in GitHub's words.</summary>
public sealed class GitHubException : Exception
{
    internal GitHubException(GitHubFailure failure, string message, Exception? inner = null)
        : base(message, inner) => Failure = failure;

    internal GitHubFailure Failure { get; }
}
