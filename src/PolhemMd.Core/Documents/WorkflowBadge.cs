namespace PolhemMd.Documents;

/// <summary>
/// GitHub's workflow status badges, for a web page. GitHub serves them without the header that lets another site's page
/// read them, so the web app reads the same workflow's status from Shields.io, which sends it (polhem-dev/polhem-md#351).
/// </summary>
internal static class WorkflowBadge
{
    private const string Shields = "https://img.shields.io/github/actions/workflow/status/";

    /// <summary>
    /// The Shields.io badge of the workflow whose GitHub badge is at <paramref name="source"/>
    /// (<c>https://github.com/{owner}/{repository}/actions/workflows/{file}/badge.svg</c>), for the same branch and
    /// event when the address names them; <see langword="null"/> for any other address.
    /// </summary>
    /// <remarks>
    /// The badge is labeled with the workflow file's name without its extension, as the workflow's own name, which
    /// GitHub's badge shows, is not in the address.
    /// </remarks>
    public static Uri? ReadableAddress(Uri source)
    {
        if (!source.IsAbsoluteUri
            || source.Scheme != Uri.UriSchemeHttps
            || !source.IsDefaultPort
            || source.UserInfo.Length > 0
            || !string.Equals(source.Host, "github.com", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
        var segments = source.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.UnescapeDataString).ToArray();
        if (segments.Length != 6 || segments[2] != "actions" || segments[3] != "workflows" || segments[5] != "badge.svg"
            || segments.Any(s => s is "." or ".." || s.Contains('/', StringComparison.Ordinal) || s.Contains('\\', StringComparison.Ordinal)))
        {
            return null;
        }
        var file = segments[4];
        var query = $"?label={Uri.EscapeDataString(Path.GetFileNameWithoutExtension(file))}";
        foreach (var part in source.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = part.Split('=', 2);
            if (pair.Length == 2 && pair[0] is "branch" or "event" && pair[1].Length > 0)
            {
                query += $"&{pair[0]}={Uri.EscapeDataString(Uri.UnescapeDataString(pair[1].Replace('+', ' ')))}";
            }
        }
        return new Uri(Shields + string.Join('/', new[] { segments[0], segments[1], file }.Select(Uri.EscapeDataString)) + query);
    }
}
