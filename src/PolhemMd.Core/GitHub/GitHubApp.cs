using System.Diagnostics.CodeAnalysis;

namespace PolhemMd.GitHub;

/// <summary>The Polhem MD GitHub App, which the app signs in through to edit files in a repository.</summary>
/// <remarks>
/// The app signs in with the device flow, which needs only the public client ID. There is no client secret: the device
/// flow and the refreshing of a token it gave both do without one.
/// </remarks>
[SuppressMessage("Minor Code Smell", "S1075:URIs should not be hardcoded", Justification = "GitHub's fixed addresses.")]
internal static class GitHubApp
{
    /// <summary>The GitHub App's client ID, which is public.</summary>
    public const string ClientId = "Iv23li6TtlbZ2Jm7S41e";

    /// <summary>The account the token is kept under in the credential store.</summary>
    public const string CredentialAccount = "github";

    /// <summary>Where the user installs the app on the repositories it may edit.</summary>
    public static Uri InstallPage { get; } = new("https://github.com/apps/polhem-md/installations/new");

    /// <summary>Where the user sees and revokes the apps they authorized.</summary>
    public static Uri AuthorizationsPage { get; } = new("https://github.com/settings/apps/authorizations");

    /// <summary>Where the user creates a fine-grained personal access token, which the web app signs in with.</summary>
    public static Uri NewTokenPage { get; } = new("https://github.com/settings/personal-access-tokens/new");

    /// <summary>Where the user sees, changes and deletes their fine-grained personal access tokens.</summary>
    public static Uri TokensPage { get; } = new("https://github.com/settings/personal-access-tokens");

    public static Uri Web { get; } = new("https://github.com/");

    public static Uri Api { get; } = new("https://api.github.com/");
}
