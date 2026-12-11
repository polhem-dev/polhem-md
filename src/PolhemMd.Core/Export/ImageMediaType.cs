namespace PolhemMd.Export;

/// <summary>Tells the media type of an image, for writing it into an exported page as a <c>data:</c> URI.</summary>
internal static class ImageMediaType
{
    private static readonly byte[] s_png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private static readonly byte[] s_jpeg = [0xFF, 0xD8, 0xFF];

    private static readonly Dictionary<string, string> s_byExtension = new(StringComparer.OrdinalIgnoreCase)
    {
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".gif"] = "image/gif",
        [".webp"] = "image/webp",
        [".svg"] = "image/svg+xml",
        [".bmp"] = "image/bmp",
        [".ico"] = "image/x-icon",
        [".avif"] = "image/avif",
    };

    /// <summary>
    /// The media type of an image: the one its bytes show, or else the one the server declared when it is an image
    /// type, or else the one its file name's extension stands for. Returns <see langword="null"/> when none of them
    /// names an image, or when the server declared another kind of content, such as the web page a site answers with in
    /// place of a missing image, so that no other kind of file is written into the page.
    /// </summary>
    /// <param name="bytes">The image's bytes.</param>
    /// <param name="declared">The media type the server sent, or <see langword="null"/>.</param>
    /// <param name="path">The path of the file or the address, whose extension is the last hint.</param>
    public static string? Of(ReadOnlySpan<byte> bytes, string? declared, string? path)
    {
        if (Sniff(bytes) is { } sniffed)
        {
            return sniffed;
        }
        if (declared is not null && declared.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
        {
            return declared.ToLowerInvariant();
        }
        // A server that does not know the type sends one of these; any other names content that is not an image.
        if (declared is not null && declared is not ("application/octet-stream" or "binary/octet-stream"))
        {
            return null;
        }
        return path is not null && s_byExtension.TryGetValue(Path.GetExtension(path), out var type) ? type : null;
    }

    /// <summary>The media type the first bytes of a raster image show, or <see langword="null"/>.</summary>
    /// <remarks>
    /// SVG is text with no signature of its own, and a bitmap's two-letter one is too short to trust, so those are told
    /// by their declared type or their extension.
    /// </remarks>
    private static string? Sniff(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith(s_png))
        {
            return "image/png";
        }
        if (bytes.StartsWith(s_jpeg))
        {
            return "image/jpeg";
        }
        if (bytes.StartsWith("GIF87a"u8) || bytes.StartsWith("GIF89a"u8))
        {
            return "image/gif";
        }
        if (bytes.Length >= 12 && bytes.StartsWith("RIFF"u8) && bytes[8..12].SequenceEqual("WEBP"u8))
        {
            return "image/webp";
        }
        return null;
    }
}
