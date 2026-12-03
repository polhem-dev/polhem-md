using System.Net;
using System.Net.Http.Headers;
using Polhem.Markdown;
using PolhemMd.Export;

namespace PolhemMd.GitHub;

/// <summary>
/// Reads the images a GitHub file shows. An image in the file's own repository is read through GitHub's API as the
/// signed-in user, so that a private repository's images show; any other image is read as the web serves it, without
/// credentials.
/// </summary>
/// <remarks>
/// IMPORTANT: the client given must not follow redirects itself. This reader follows them, asking the caller about each
/// target first, and sends the token only with the first request, which goes to GitHub's API. A redirect is followed
/// without the token, wherever it leads.
/// </remarks>
internal sealed class GitHubImageReader(HttpClient http, GitHubSession session)
{
    /// <summary>The most redirects followed for one image.</summary>
    public const int MaxRedirects = 5;

    private const string ApiVersion = "2022-11-28";

    private const string RawHost = "raw.githubusercontent.com";

    private static readonly ProductInfoHeaderValue s_userAgent =
        new("PolhemMD", typeof(GitHubImageReader).Assembly.GetName().Version?.ToString(3) ?? "0");

    /// <summary>
    /// Reads the image at <paramref name="source"/>, which <paramref name="document"/> shows. Returns
    /// <see langword="null"/> when it cannot be had or is not an image.
    /// </summary>
    /// <param name="source">The image's address, as the preview resolved it against the file's raw address.</param>
    /// <param name="document">The GitHub file that shows the image.</param>
    /// <param name="mayRequest">Whether a redirect's target may be requested, by the rules the preview loads images under.</param>
    /// <param name="cancellationToken">Ends the read.</param>
    public async Task<MarkdownImageContent?> ReadAsync(Uri source, GitHubFile document, Func<Uri, bool> mayRequest, CancellationToken cancellationToken)
    {
        if (!IsWeb(source))
        {
            return null;
        }
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(ExportImages.Timeout);
        try
        {
            var address = source;
            string? token = null;
            if (ApiAddress(source, document) is { } api && await TokenAsync(timeout.Token) is { } signedIn)
            {
                address = api;
                token = signedIn;
            }
            for (var redirects = 0; ; redirects++)
            {
                using var request = Request(address, token);
                using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
                if (IsRedirect(response.StatusCode))
                {
                    if (redirects == MaxRedirects || response.Headers.Location is not { } location)
                    {
                        return null;
                    }
                    var target = location.IsAbsoluteUri ? location : new Uri(address, location);
                    if (!IsWeb(target) || (address.Scheme == Uri.UriSchemeHttps && target.Scheme != Uri.UriSchemeHttps) || !mayRequest(target))
                    {
                        return null;
                    }
                    address = target;
                    // IMPORTANT: the token never goes with a redirect, not even to GitHub's own hosts.
                    token = null;
                    continue;
                }
                if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > ExportImages.MaxBytes)
                {
                    return null;
                }
                var bytes = await ExportImages.ReadLimitedAsync(await response.Content.ReadAsStreamAsync(timeout.Token), timeout.Token);
                // The API declares its raw media type, not the image's, so the image's own bytes decide.
                var declared = token is null ? response.Content.Headers.ContentType?.MediaType : null;
                return bytes is null ? null : ExportImages.Content(bytes, declared, source.AbsolutePath);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }

    /// <summary>
    /// The API address that reads the image at <paramref name="source"/> when it is a raw address in the same repository
    /// as <paramref name="document"/>; <see langword="null"/> for any other address, which is read without credentials.
    /// </summary>
    internal static Uri? ApiAddress(Uri source, GitHubFile document)
    {
        if (source.Scheme != Uri.UriSchemeHttps
            || !source.IsDefaultPort
            || source.UserInfo.Length > 0
            || !string.Equals(source.Host, RawHost, StringComparison.OrdinalIgnoreCase)
            || !GitHubFile.TryParse(source, out var image)
            || !string.Equals(image.Owner, document.Owner, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(image.Repository, document.Repository, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
        // An escaped slash or dot in the address must not walk the API path out of the repository's contents.
        var segments = image.Path.Split('/');
        if (segments.Any(s => s is "" or "." or ".." || s.Contains('\\', StringComparison.Ordinal)))
        {
            return null;
        }
        var contents = $"repos/{Uri.EscapeDataString(document.Owner)}/{Uri.EscapeDataString(document.Repository)}/contents/";
        var address = new Uri(GitHubApp.Api, contents + string.Join('/', segments.Select(Uri.EscapeDataString)) + "?ref=" + Uri.EscapeDataString(image.Branch));
        return address.Host == GitHubApp.Api.Host && address.AbsolutePath.StartsWith("/" + contents, StringComparison.Ordinal) ? address : null;
    }

    private async Task<string?> TokenAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await session.AccessTokenAsync(cancellationToken);
        }
        catch (GitHubException)
        {
            // Signed out since the file was opened: the image is read as anyone may read it, which a public one allows.
            return null;
        }
    }

    private static HttpRequestMessage Request(Uri address, string? token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.UserAgent.Add(s_userAgent);
        if (token is null)
        {
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("image/*"));
        }
        else
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github.raw+json"));
            request.Headers.Add("X-GitHub-Api-Version", ApiVersion);
        }
        return request;
    }

    private static bool IsWeb(Uri address) =>
        address.IsAbsoluteUri && (address.Scheme == Uri.UriSchemeHttps || address.Scheme == Uri.UriSchemeHttp);

    private static bool IsRedirect(HttpStatusCode status) =>
        status is HttpStatusCode.MovedPermanently or HttpStatusCode.Found or HttpStatusCode.SeeOther
            or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect;
}
