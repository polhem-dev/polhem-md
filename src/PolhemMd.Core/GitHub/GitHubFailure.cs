namespace PolhemMd.GitHub;

/// <summary>Why a request to GitHub failed, which decides what the app offers the user next.</summary>
internal enum GitHubFailure
{
    /// <summary>GitHub could not be reached, or answered with an error the app has no remedy for.</summary>
    Other,

    /// <summary>The user is not signed in, or the sign-in ran out or was revoked; signing in again helps.</summary>
    SignInNeeded,

    /// <summary>
    /// The repository or file was not found. For a private repository this is also how GitHub answers when the app is not
    /// installed on it, so installing the app may help.
    /// </summary>
    NotFound,

    /// <summary>The app is not installed on the repository, so it may read it at most; installing the app helps.</summary>
    NotInstalled,

    /// <summary>GitHub refused the change, as a branch's rules or a missing permission do.</summary>
    Refused,
}
