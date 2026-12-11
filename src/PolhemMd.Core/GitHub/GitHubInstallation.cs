namespace PolhemMd.GitHub;

/// <summary>Where the GitHub App is installed: an account or organization, and whether it reaches all its repositories.</summary>
/// <param name="Account">The login of the user or organization.</param>
/// <param name="Organization">Whether the account is an organization rather than a person.</param>
/// <param name="AllRepositories">Whether the app reaches all the account's repositories, rather than those picked.</param>
internal sealed record GitHubInstallation(string Account, bool Organization, bool AllRepositories);
