using System.Globalization;
using System.Text;

namespace PolhemMd.Documents;

/// <summary>
/// Where an image pasted or dropped into a document is kept, what it is named, and the Markdown that shows it: a file in
/// the <see cref="Folder"/> beside the document, linked by a path relative to the document.
/// </summary>
internal static class ImageNames
{
    /// <summary>The folder beside the document that its pasted images go to.</summary>
    public const string Folder = "images";

    /// <summary>The extension of an image that has no file name, such as a screenshot, which is kept as PNG.</summary>
    public const string BitmapExtension = ".png";

    /// <summary>The size above which the user is asked before an image is added, as GitHub warns of large files.</summary>
    public const long LargeBytes = 10 * 1024 * 1024;

    private static readonly HashSet<string> s_extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".gif", ".webp", ".svg", ".bmp", ".avif",
    };

    /// <summary>Whether a file is an image, by its extension.</summary>
    public static bool IsImageFile(string path) => s_extensions.Contains(Path.GetExtension(path));

    /// <summary>
    /// The name to keep an image under: its own file name when it has one, in characters every system and a Markdown
    /// link take, or else <c>image-</c> and the date and time. When <paramref name="isTaken"/> says the name is used, a
    /// number follows it: <c>-2</c>, <c>-3</c> and on.
    /// </summary>
    /// <param name="original">The image's own file name, or <see langword="null"/> for one that has none.</param>
    /// <param name="now">The time the image was pasted, for an image that has no name.</param>
    /// <param name="isTaken">Whether a name is used already, by a file or by another image waiting to be submitted.</param>
    public static string Choose(string? original, DateTime now, Func<string, bool> isTaken)
    {
        var stem = original is null ? null : Clean(Path.GetFileNameWithoutExtension(original));
        var extension = original is null ? BitmapExtension : Path.GetExtension(original).ToLowerInvariant();
        if (string.IsNullOrEmpty(stem))
        {
            stem = "image-" + now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        }
        var name = stem + extension;
        var number = 1;
        while (isTaken(name))
        {
            number++;
            name = $"{stem}-{number.ToString(CultureInfo.InvariantCulture)}{extension}";
        }
        return name;
    }

    /// <summary>The image's path relative to the document, as a Markdown link writes it.</summary>
    public static string RelativePath(string name) => Folder + "/" + name;

    /// <summary>
    /// The Markdown that shows the image, with its name for the text read in its place: <c>![name](images/name.png)</c>.
    /// A path with a space or a parenthesis is put in angle brackets, which Markdown takes as it is.
    /// </summary>
    public static string Markdown(string name)
    {
        var path = RelativePath(name);
        if (path.AsSpan().IndexOfAny(" ()") >= 0)
        {
            path = "<" + path + ">";
        }
        var alt = new StringBuilder();
        foreach (var c in Path.GetFileNameWithoutExtension(name))
        {
            if (c is '[' or ']' or '\\')
            {
                alt.Append('\\');
            }
            alt.Append(c);
        }
        return $"![{alt}]({path})";
    }

    /// <summary>
    /// Keeps letters, digits, spaces, dots, dashes, underscores and parentheses, and turns anything else into a dash:
    /// what one system or a link cannot take, such as <c>:</c>, <c>#</c> or <c>%</c>.
    /// </summary>
    private static string Clean(string text)
    {
        var name = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormC))
        {
            name.Append(char.IsLetterOrDigit(c) || c is ' ' or '.' or '-' or '_' or '(' or ')' ? c : '-');
        }
        return name.ToString().Trim(' ', '.');
    }
}
