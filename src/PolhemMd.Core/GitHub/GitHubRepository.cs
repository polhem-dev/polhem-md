namespace PolhemMd.GitHub;

/// <summary>What the app needs to know of a repository to list it, open it, and choose how to bring a change to it.</summary>
/// <param name="Owner">The owner, as GitHub spells it.</param>
/// <param name="Name">The repository's name, as GitHub spells it.</param>
/// <param name="CanPush">Whether the signed-in user may write to it, or <see langword="null"/> when GitHub did not say.</param>
/// <param name="DefaultBranch">The branch the repository opens on, or <see langword="null"/> when GitHub did not say.</param>
internal sealed record GitHubRepository(string Owner, string Name, bool? CanPush, string? DefaultBranch = null)
{
    /// <summary>The repository as GitHub writes it, <c>owner/name</c>.</summary>
    public string FullName => $"{Owner}/{Name}";

    /// <summary>
    /// Reads the repository from the address of its page, <c>https://github.com/{owner}/{repo}</c>, with or without
    /// <c>.git</c> and a trailing slash. An address of a page inside the repository, such as a file's, is not one.
    /// </summary>
    public static bool TryParse(Uri address, out GitHubRepository repository)
    {
        repository = null!;
        if (address.Scheme != Uri.UriSchemeHttps || address.Host.ToLowerInvariant() is not ("github.com" or "www.github.com"))
        {
            return false;
        }
        var segments = address.AbsolutePath.Trim('/').Split('/').Select(Uri.UnescapeDataString).ToArray();
        if (segments is not [var owner, var name] || owner.Length == 0 || name.Length == 0)
        {
            return false;
        }
        if (name.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
        {
            name = name[..^4];
        }
        repository = new GitHubRepository(owner, name, CanPush: null);
        return name.Length > 0;
    }
}
