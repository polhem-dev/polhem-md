using System.Security.Cryptography;
using System.Text;

namespace PolhemMd.AI;

/// <summary>Names what the app keeps about a document after a hash of its path, so nothing is written next to it.</summary>
internal static class DocumentKey
{
    /// <summary>The file name for a document. Paths that the file system treats as one share a name.</summary>
    public static string FileName(string documentPath)
    {
        var key = Path.GetFullPath(documentPath);
        if (!OperatingSystem.IsLinux())
        {
            key = key.ToUpperInvariant();
        }
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key))) + ".json";
    }

    /// <summary>A hash of a document's text, to tell whether what was kept still matches it.</summary>
    public static string TextHash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
