namespace PolhemMd.Documents;

/// <summary>
/// The addresses of Markdown documents on the web: which text is one, the file behind a page that shows it, and which
/// images come from the document's own site.
/// </summary>
internal static class RemoteAddress
{
    // The hosts one code host serves its files and images from. An image from any of them belongs with a document from
    // any other of them, as the same service holds both.
    private static readonly string[][] s_families =
    [
        [
            "github.com", "raw.githubusercontent.com", "gist.githubusercontent.com", "user-images.githubusercontent.com",
            "private-user-images.githubusercontent.com", "camo.githubusercontent.com", "avatars.githubusercontent.com",
            "objects.githubusercontent.com", "gist.github.com",
        ],
    ];

    /// <summary>Reads an <c>http</c> or <c>https</c> address from text, as typed or dropped; anything else is not one.</summary>
    public static bool TryParse(string? text, out Uri address)
    {
        address = null!;
        if (string.IsNullOrWhiteSpace(text) || !Uri.TryCreate(text.Trim(), UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) || uri.Host.Length == 0)
        {
            return false;
        }
        address = uri;
        return true;
    }

    /// <summary>
    /// The address of the file itself when <paramref name="address"/> is a page that shows a file, as a GitHub or GitLab
    /// file page or a gist is; any other address as it is.
    /// </summary>
    public static Uri ToFile(Uri address)
    {
        var segments = address.AbsolutePath.Trim('/').Split('/');
        var host = address.Host.ToLowerInvariant();
        // github.com/{owner}/{repo}/blob/{ref}/{path} is served as raw.githubusercontent.com/{owner}/{repo}/{ref}/{path}.
        if (host is "github.com" or "www.github.com" && segments.Length >= 5 && segments[2] == "blob")
        {
            var path = string.Join('/', segments.Skip(3));
            return new Uri($"https://raw.githubusercontent.com/{segments[0]}/{segments[1]}/{path}");
        }
        // gitlab.com/{group}/{project}/-/blob/{ref}/{path} is served at the same place with raw in place of blob.
        var blob = Array.IndexOf(segments, "blob");
        if (host == "gitlab.com" && blob > 1 && segments[blob - 1] == "-")
        {
            segments[blob] = "raw";
            return new UriBuilder(address) { Path = "/" + string.Join('/', segments), Query = string.Empty, Fragment = string.Empty }.Uri;
        }
        // gist.github.com/{owner}/{id} is served, its first file, at gist.githubusercontent.com/{owner}/{id}/raw.
        if (host == "gist.github.com" && segments.Length == 2)
        {
            return new Uri($"https://gist.githubusercontent.com/{segments[0]}/{segments[1]}/raw");
        }
        return address;
    }

    /// <summary>
    /// The page that shows the file at <paramref name="file"/> when it is a raw GitHub, GitLab or gist file, as
    /// <see cref="ToFile"/> reads a page's file from; any other address as it is.
    /// </summary>
    public static Uri ToPage(Uri file)
    {
        var segments = file.AbsolutePath.Trim('/').Split('/');
        var host = file.Host.ToLowerInvariant();
        // raw.githubusercontent.com/{owner}/{repo}/{ref}/{path} is shown at github.com/{owner}/{repo}/blob/{ref}/{path}.
        if (host == "raw.githubusercontent.com" && segments.Length >= 4)
        {
            return new Uri($"https://github.com/{segments[0]}/{segments[1]}/blob/{string.Join('/', segments.Skip(2))}");
        }
        // gitlab.com/{group}/{project}/-/raw/{ref}/{path} is shown at the same place with blob in place of raw.
        var raw = Array.IndexOf(segments, "raw");
        if (host == "gitlab.com" && raw > 1 && segments[raw - 1] == "-")
        {
            segments[raw] = "blob";
            return new UriBuilder(file) { Path = "/" + string.Join('/', segments), Query = string.Empty, Fragment = string.Empty }.Uri;
        }
        // gist.githubusercontent.com/{owner}/{id}/raw/... is shown at gist.github.com/{owner}/{id}.
        if (host == "gist.githubusercontent.com" && segments.Length >= 3 && segments[2] == "raw")
        {
            return new Uri($"https://gist.github.com/{segments[0]}/{segments[1]}");
        }
        return file;
    }

    /// <summary>
    /// Whether an image comes from the document's own site: the same scheme and host, or two hosts of one code host, and
    /// never <c>http</c> when the document came over <c>https</c>.
    /// </summary>
    public static bool IsSameOrigin(Uri image, Uri document)
    {
        if (image.Scheme == Uri.UriSchemeHttp && document.Scheme == Uri.UriSchemeHttps)
        {
            return false;
        }
        if (string.Equals(image.Host, document.Host, StringComparison.OrdinalIgnoreCase))
        {
            return image.Scheme == document.Scheme;
        }
        return image.Scheme == Uri.UriSchemeHttps && Array.Exists(s_families, family =>
            family.Contains(image.Host, StringComparer.OrdinalIgnoreCase) && family.Contains(document.Host, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>The name a document from the web is shown by: its file name, or its host for a bare address.</summary>
    public static string DisplayName(Uri address)
    {
        var last = address.Segments.LastOrDefault()?.Trim('/');
        return string.IsNullOrEmpty(last) ? address.Host : Uri.UnescapeDataString(last);
    }

    /// <summary>Whether a link points to a Markdown document on the web, for the app to open rather than the browser.</summary>
    public static bool IsMarkdown(Uri address) =>
        (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps) && DocumentFile.IsMarkdownFile(address.AbsolutePath);
}
