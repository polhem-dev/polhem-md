using System.Diagnostics.CodeAnalysis;
using System.Net;
using PolhemMd.GitHub;
using PolhemMd.Views;

namespace PolhemMd.Updates;

/// <summary>
/// Reads the latest version of the app from the repository's GitHub Releases, where every version is published. The
/// app has no server of its own, so this is how it learns of a new one.
/// </summary>
internal static class ReleaseFeed
{
    /// <summary>The latest release: GitHub leaves out drafts and pre-releases. The request needs no sign-in.</summary>
    [SuppressMessage("Minor Code Smell", "S1075:URIs should not be hardcoded", Justification = "The project's own releases, the one place versions are published.")]
    public static Uri Latest { get; } = new("https://api.github.com/repos/polhem-dev/polhem-md/releases/latest");

    /// <summary>The page that lists every release, where a release whose own page cannot be trusted sends the user instead.</summary>
    public static Uri ReleasesPage { get; } = new(ProjectLinks.Repository + "/releases");

    /// <summary>The latest release, or <see langword="null"/> when none is published or its tag names no version.</summary>
    /// <exception cref="GitHubException">GitHub could not be reached, or refused the request.</exception>
    public static async Task<AppRelease?> ReadLatestAsync(HttpClient http, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Latest);
        var (status, json) = await GitHubHttp.SendAsync(http, request, cancellationToken);
        if (status == HttpStatusCode.NotFound)
        {
            return null;
        }
        if (status != HttpStatusCode.OK)
        {
            throw new GitHubException(GitHubFailure.Other, GitHubHttp.Message(json, $"GitHub answered {(int)status}."));
        }
        if (AppVersion.Parse(GitHubHttp.String(json, "tag_name")) is not { } version)
        {
            return null;
        }
        return new AppRelease(version, PageOf(GitHubHttp.String(json, "html_url")), GitHubHttp.String(json, "body") ?? "");
    }

    /// <summary>
    /// The release's own page when it is one of this repository's releases, and else the page of every release: the
    /// address is opened in the browser, so it is never taken from the answer as it is.
    /// </summary>
    private static Uri PageOf(string? address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var page)
            && page.Scheme == Uri.UriSchemeHttps
            && page.IsDefaultPort
            && string.Equals(page.Host, ReleasesPage.Host, StringComparison.OrdinalIgnoreCase)
            && page.AbsolutePath.StartsWith(ReleasesPage.AbsolutePath + "/", StringComparison.Ordinal)
                ? page
                : ReleasesPage;
}
