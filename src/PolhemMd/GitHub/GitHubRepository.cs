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
}
