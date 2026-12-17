namespace PolhemMd.Documents;

/// <summary>
/// The sites the user trusts to load images from in a document from the web, kept by host name in
/// <see cref="Settings.AppSettings.TrustedImageSites"/> (polhem-dev/polhem-md#368).
/// </summary>
internal static class ImageSites
{
    /// <summary>
    /// Reads the host name of a site from what the user typed: a host such as <c>img.shields.io</c>, or an <c>http</c> or
    /// <c>https</c> address whose host is taken. Anything else is not a site.
    /// </summary>
    public static bool TryReadHost(string? text, out string host)
    {
        host = string.Empty;
        var trimmed = text?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return false;
        }
        if (!trimmed.Contains("://", StringComparison.Ordinal))
        {
            trimmed = "https://" + trimmed;
        }
        if (!RemoteAddress.TryParse(trimmed, out var address) || address.HostNameType is UriHostNameType.Unknown)
        {
            return false;
        }
        host = address.Host.ToLowerInvariant();
        return true;
    }

    /// <summary>
    /// Whether an image of a document from the web comes from a trusted site: its host is one of
    /// <paramref name="sites"/>, case ignored, and it is not <c>http</c> when the document came over <c>https</c>.
    /// A site's subdomains are not trusted with it.
    /// </summary>
    public static bool Allows(IEnumerable<string> sites, Uri image, Uri document)
    {
        if (image.Scheme == Uri.UriSchemeHttp && document.Scheme == Uri.UriSchemeHttps)
        {
            return false;
        }
        return (image.Scheme == Uri.UriSchemeHttp || image.Scheme == Uri.UriSchemeHttps)
            && sites.Contains(image.Host, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Adds the hosts to <paramref name="sites"/> that are not in it yet, case ignored; returns whether any was.</summary>
    public static bool Add(List<string> sites, IEnumerable<string> hosts)
    {
        var added = false;
        foreach (var host in hosts)
        {
            if (!sites.Contains(host, StringComparer.OrdinalIgnoreCase))
            {
                sites.Add(host.ToLowerInvariant());
                added = true;
            }
        }
        return added;
    }
}
