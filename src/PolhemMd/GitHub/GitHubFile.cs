namespace PolhemMd.GitHub;

/// <summary>A file on a branch of a GitHub repository.</summary>
/// <param name="Owner">The user or organization that owns the repository.</param>
/// <param name="Repository">The repository's name.</param>
/// <param name="Branch">The branch, or another ref when the address named one.</param>
/// <param name="Path">The file's path in the repository, with <c>/</c> between folders.</param>
internal sealed record GitHubFile(string Owner, string Repository, string Branch, string Path)
{
    /// <summary>The repository as GitHub writes it, <c>owner/name</c>.</summary>
    public string FullName => $"{Owner}/{Repository}";

    /// <summary>The file's name, after the last folder.</summary>
    public string Name => Path[(Path.LastIndexOf('/') + 1)..];

    /// <summary>The page that shows the file on GitHub.</summary>
    public Uri WebAddress => new(GitHubApp.Web, $"{Escape(Owner)}/{Escape(Repository)}/blob/{Escape(Branch)}/{EscapePath(Path)}");

    /// <summary>The address the file's own text is served at.</summary>
    public Uri RawAddress => new($"https://raw.githubusercontent.com/{Escape(Owner)}/{Escape(Repository)}/{Escape(Branch)}/{EscapePath(Path)}");

    /// <summary>The path in the repository of a file named by its path relative to this one's folder.</summary>
    public string Beside(string relativePath) => Path[..(Path.LastIndexOf('/') + 1)] + relativePath;

    /// <summary>The same file on another branch, or in a fork.</summary>
    public GitHubFile On(string owner, string repository, string branch) => this with { Owner = owner, Repository = repository, Branch = branch };

    /// <summary>
    /// Reads the file a GitHub file page or a raw file address names. Any other address is not one.
    /// </summary>
    /// <remarks>
    /// NOTE: an address does not say where the ref ends and the path begins, so the first segment after the repository
    /// is taken for the ref. A branch whose name has a slash in it, such as <c>docs/next</c>, is read wrongly; GitHub
    /// then finds no such branch, and the document opens to read only.
    /// </remarks>
    public static bool TryParse(Uri address, out GitHubFile file)
    {
        file = null!;
        if (address.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }
        var segments = address.AbsolutePath.Trim('/').Split('/').Select(Uri.UnescapeDataString).ToArray();
        var host = address.Host.ToLowerInvariant();
        int refAt;
        if (host is "github.com" or "www.github.com" && segments.Length >= 5 && segments[2] == "blob")
        {
            refAt = 3;
        }
        else if (host == "raw.githubusercontent.com" && segments.Length >= 4)
        {
            refAt = 2;
            // The raw host also serves a branch by its full ref, refs/heads/{branch}.
            if (segments.Length >= 6 && segments[2] == "refs" && segments[3] == "heads")
            {
                refAt = 4;
            }
        }
        else
        {
            return false;
        }
        var path = string.Join('/', segments.Skip(refAt + 1));
        if (path.Length == 0 || segments[0].Length == 0 || segments[1].Length == 0 || segments[refAt].Length == 0)
        {
            return false;
        }
        file = new GitHubFile(segments[0], segments[1], segments[refAt], path);
        return true;
    }

    private static string Escape(string segment) => Uri.EscapeDataString(segment);

    private static string EscapePath(string path) => string.Join('/', path.Split('/').Select(Escape));
}
