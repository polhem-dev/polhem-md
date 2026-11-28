using System.Text;

namespace PolhemMd.Documents;

/// <summary>Reads and writes Markdown files as UTF-8.</summary>
internal static class DocumentFile
{
    private static readonly UTF8Encoding s_utf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>The file extensions the app opens as Markdown.</summary>
    public static readonly IReadOnlySet<string> MarkdownExtensions =
        new HashSet<string>([".md", ".markdown", ".mdown", ".mkd", ".mkdn"], StringComparer.OrdinalIgnoreCase);

    public static bool IsMarkdownFile(string path) => MarkdownExtensions.Contains(Path.GetExtension(path));

    public static DocumentText Read(string path)
    {
        var bytes = File.ReadAllBytes(path);
        var preamble = Encoding.UTF8.Preamble;
        var hasBom = bytes.AsSpan().StartsWith(preamble);
        var text = s_utf8.GetString(hasBom ? bytes.AsSpan(preamble.Length) : bytes);
        return new DocumentText(text, hasBom);
    }

    /// <summary>
    /// Writes the text to a temporary file beside the target and moves it over the target, so a crash or a full disk
    /// never leaves the file half written.
    /// </summary>
    public static void Write(string path, DocumentText content)
    {
        var directory = Path.GetDirectoryName(path) ?? throw new ArgumentException("The path has no directory.", nameof(path));
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(directory, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                if (content.HasByteOrderMark)
                {
                    stream.Write(Encoding.UTF8.Preamble);
                }
                stream.Write(s_utf8.GetBytes(content.Text));
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }
}
