using Polhem.Markdown;
using PolhemMd.Documents;

namespace PolhemMd.Export;

/// <summary>
/// Writes a document as one standalone HTML page, with its images in it, so the file can be opened or passed on alone.
/// </summary>
/// <remarks>
/// The page comes from <see cref="MarkdownHtml.ToPage"/>, under the preview's options. An image is written into the page
/// only when the preview loads it too. One the preview holds back never becomes a link, which would tell its site the
/// page is being read once it is opened; nor does a file on this computer, whose link names the user's folders.
/// </remarks>
internal static class HtmlExport
{
    /// <summary>The extension of an exported page.</summary>
    public const string Extension = "html";

    /// <summary>How many images are read at once.</summary>
    private const int ParallelReads = 4;

    /// <summary>
    /// A transparent image of one pixel, written in place of an image that may be neither embedded nor linked to.
    /// </summary>
    /// <remarks>
    /// NOTE: the package writes an image as its alternative text only when its options refuse its source.
    /// <see cref="RestrictHosts"/> does that for most held-back images; this covers the rest.
    /// </remarks>
    private static readonly MarkdownImageContent s_blank = new("image/gif", Convert.FromBase64String("R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7"));

    /// <summary>The name the save dialog suggests: the document's, with the page's extension in place of Markdown's.</summary>
    /// <param name="displayName">The document's name: its file name, the name in its address, or "Untitled".</param>
    public static string SuggestedFileName(string displayName)
    {
        var name = DocumentFile.IsMarkdownFile(displayName) ? Path.GetFileNameWithoutExtension(displayName) : displayName;
        return $"{name}.{Extension}";
    }

    /// <summary>Writes the page.</summary>
    /// <param name="markdown">The text, as the editor has it.</param>
    /// <param name="createOptions">
    /// Makes the preview's options for the document; called for each pass, so the options may be changed for one.
    /// </param>
    /// <param name="styleSheet">The CSS the page adds after the package's.</param>
    /// <param name="allowsImage">Whether the preview loads the image at an address, which decides whether it is read.</param>
    /// <param name="readImage">Reads an image, or returns <see langword="null"/> when it cannot be had.</param>
    /// <param name="cancellationToken">Ends the reading of the images.</param>
    public static async Task<string> WritePageAsync(
        string markdown,
        Func<MarkdownOptions> createOptions,
        string styleSheet,
        Func<Uri, bool> allowsImage,
        Func<Uri, CancellationToken, Task<MarkdownImageContent?>> readImage,
        CancellationToken cancellationToken)
    {
        // The package passes every image source that its options let through as it writes the HTML, so a first pass
        // collects them. It cannot wait for a download, so the images are read in between.
        var sources = new HashSet<Uri>();
        MarkdownHtml.ToFragment(markdown, createOptions(), new MarkdownHtmlOptions
        {
            ImageContent = source =>
            {
                sources.Add(source);
                return null;
            },
        });

        var allowed = sources.Where(allowsImage).ToList();
        var contents = new Dictionary<Uri, MarkdownImageContent>();
        await Parallel.ForEachAsync(
            allowed,
            new ParallelOptions { MaxDegreeOfParallelism = ParallelReads, CancellationToken = cancellationToken },
            async (source, token) =>
            {
                if (await readImage(source, token) is { } content)
                {
                    lock (contents)
                    {
                        contents[source] = content;
                    }
                }
            });

        var options = createOptions();
        if (allowed.Count < sources.Count)
        {
            RestrictHosts(options, allowed);
        }
        return MarkdownHtml.ToPage(markdown, options, new MarkdownHtmlOptions
        {
            StyleSheet = styleSheet,
            ImageContent = source => contents.TryGetValue(source, out var content) ? content : Fallback(source, allowsImage),
        });
    }

    /// <summary>
    /// What an image that could not be read becomes: an image on the web the preview loads stays a link, as it would be
    /// without the export, and any other is left blank.
    /// </summary>
    private static MarkdownImageContent? Fallback(Uri source, Func<Uri, bool> allowsImage) =>
        !source.IsFile && allowsImage(source) ? null : s_blank;

    /// <summary>
    /// Lets the page link to images only on the hosts of those the preview loads, so the held-back ones show their
    /// alternative text.
    /// </summary>
    /// <remarks>
    /// The package matches a host only for an image that has one, so a file on this computer would show as text too.
    /// When the preview loads such a file, the hosts are left open and the held-back images are left blank instead.
    /// </remarks>
    private static void RestrictHosts(MarkdownOptions options, List<Uri> allowed)
    {
        if (allowed.Exists(source => source.IsFile))
        {
            return;
        }
        if (allowed.Count == 0)
        {
            // An empty set of hosts allows any host, so no image on the web may be linked to at all.
            options.AllowedImageSchemes.Clear();
            return;
        }
        foreach (var source in allowed)
        {
            options.AllowedImageHosts.Add(source.IsDefaultPort ? source.IdnHost : $"{source.IdnHost}:{source.Port}");
        }
    }
}
