using System.Collections.Concurrent;
using PolhemMd.Documents;

namespace PolhemMd.GoogleDrive;

/// <summary>
/// The texts of the Drive files a search of a Drive workspace read, each with the revision it was read at, so a file is
/// downloaded again only once it changed: there is no search on Drive that finds text as the search of a folder does.
/// </summary>
internal sealed class DriveTextCache
{
    /// <summary>The most characters kept; past it the texts kept are dropped, and read again when searched.</summary>
    internal const long MaxCharacters = 64L * 1024 * 1024;

    private readonly ConcurrentDictionary<string, (string Revision, string Text)> _texts = new(StringComparer.Ordinal);
    private long _characters;

    /// <summary>
    /// The file's text at the revision the listing gave: the one kept when it is at that revision, else the one Drive has
    /// now. Returns <see langword="null"/> when Drive could not give it, so the search goes on without it.
    /// </summary>
    public async Task<string?> TextAsync(DriveClient client, DriveFile file, CancellationToken cancellationToken)
    {
        if (_texts.TryGetValue(file.Id, out var kept) && kept.Revision == file.Revision)
        {
            return kept.Text;
        }
        string text;
        try
        {
            text = DocumentFile.Decode(await client.DownloadAsync(file.Id, RemoteDocumentLoader.MaxBytes, cancellationToken)).Text;
        }
        catch (DriveException)
        {
            return null;
        }
        if (Interlocked.Add(ref _characters, text.Length) > MaxCharacters)
        {
            _texts.Clear();
            Interlocked.Exchange(ref _characters, text.Length);
        }
        _texts[file.Id] = (file.Revision, text);
        return text;
    }
}
