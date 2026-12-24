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

    public static DocumentText Read(string path) => Decode(File.ReadAllBytes(path));

    /// <summary>Reads a file's bytes as UTF-8 text, noting whether they start with a byte order mark.</summary>
    public static DocumentText Decode(ReadOnlySpan<byte> bytes)
    {
        var preamble = Encoding.UTF8.Preamble;
        var hasBom = bytes.StartsWith(preamble);
        var text = s_utf8.GetString(hasBom ? bytes[preamble.Length..] : bytes);
        return new DocumentText(text, hasBom);
    }

    /// <summary>The bytes a file with the text holds: UTF-8, after a byte order mark when the text had one.</summary>
    public static byte[] Encode(DocumentText content)
    {
        var text = s_utf8.GetBytes(content.Text);
        if (!content.HasByteOrderMark)
        {
            return text;
        }
        var preamble = Encoding.UTF8.Preamble;
        var bytes = new byte[preamble.Length + text.Length];
        preamble.CopyTo(bytes);
        text.CopyTo(bytes, preamble.Length);
        return bytes;
    }

    /// <summary>
    /// Writes the text to a temporary file beside the target and moves it over the target, so a crash or a full disk
    /// never leaves the file half written.
    /// </summary>
    public static void Write(string path, DocumentText content) => Write(path, Encode(content));

    /// <summary>Writes <paramref name="bytes"/> to <paramref name="path"/> the same way, through a temporary file beside it.</summary>
    /// <remarks>
    /// Where the folder does not let a file be added but the file itself may be written, the bytes go straight into the
    /// file. That is the App Sandbox's case for a file the user opened by itself, whose folder stays closed to the app.
    /// </remarks>
    public static void Write(string path, ReadOnlySpan<byte> bytes)
    {
        var directory = Path.GetDirectoryName(path) ?? throw new ArgumentException("The path has no directory.", nameof(path));
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(directory, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        try
        {
            FileStream created;
            try
            {
                created = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            }
            catch (UnauthorizedAccessException)
            {
                WriteInPlace(path, bytes);
                return;
            }
            using (created)
            {
                created.Write(bytes);
                created.Flush(flushToDisk: true);
            }
            MoveOver(temporary, path, deleteFirst: OperatingSystem.IsBrowser());
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    /// <summary>Moves the temporary file to the path, over the file there if there is one.</summary>
    /// <remarks>
    /// The browser needs the file deleted first: its in-memory file system still finds a file that a move
    /// replaced, by its path, once the file that replaced it is deleted (polhem-dev/polhem-md#395). Elsewhere the file
    /// would be lost if the app ended between the two steps.
    /// </remarks>
    internal static void MoveOver(string temporary, string path, bool deleteFirst)
    {
        if (deleteFirst)
        {
            File.Delete(path);
        }
        File.Move(temporary, path, overwrite: true);
    }

    private static void WriteInPlace(string path, ReadOnlySpan<byte> bytes)
    {
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        stream.Write(bytes);
        stream.Flush(flushToDisk: true);
    }
}
