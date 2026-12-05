using System.Runtime.CompilerServices;
using PolhemMd.Documents;

namespace PolhemMd.Folders;

/// <summary>
/// Finds a text in the Markdown files <see cref="FolderScanner"/> lists, reading each file again on every search: there
/// is no index.
/// </summary>
internal static class FolderSearch
{
    /// <summary>The most matches a search shows, so a very common text stays quick to list.</summary>
    public const int MaxMatches = 2000;

    /// <summary>
    /// Finds <paramref name="query"/> in the files of <paramref name="entries"/>, in the order the sidebar lists them,
    /// and yields the matches of each file that has some as it is read. The files are read and searched off the calling
    /// thread. A file in <paramref name="openTexts"/> is searched as that text, as a tab holds it with changes not yet
    /// saved; the others are read from disk, and one that cannot be read is skipped.
    /// </summary>
    /// <param name="entries">What <see cref="FolderScanner.Scan"/> listed.</param>
    /// <param name="query">The text to find. An empty text finds nothing.</param>
    /// <param name="matchCase">Whether case must match; otherwise it is ignored, as by the find in a document.</param>
    /// <param name="openTexts">The texts of open files with changes not yet saved, by full path.</param>
    /// <param name="cancellationToken">Stops the search.</param>
    public static async IAsyncEnumerable<FolderSearchFile> SearchAsync(
        IReadOnlyList<FolderEntry> entries,
        string query,
        bool matchCase,
        IReadOnlyDictionary<string, string> openTexts,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (query.Length == 0)
        {
            yield break;
        }
        var budget = MaxMatches;
        foreach (var path in Files(entries))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var matches = await Task.Run(() => SearchFile(path, query, matchCase, openTexts), cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (matches.Count == 0)
            {
                continue;
            }
            if (matches.Count >= budget)
            {
                yield return new FolderSearchFile(path, matches.Take(budget).ToList(), true);
                yield break;
            }
            budget -= matches.Count;
            yield return new FolderSearchFile(path, matches, false);
        }
    }

    /// <summary>The files of <paramref name="entries"/>, depth first in the order they are listed.</summary>
    public static IEnumerable<string> Files(IReadOnlyList<FolderEntry> entries)
    {
        foreach (var entry in entries)
        {
            if (entry.IsDirectory)
            {
                foreach (var path in Files(entry.Children))
                {
                    yield return path;
                }
            }
            else
            {
                yield return entry.FullPath;
            }
        }
    }

    /// <summary>
    /// The places <paramref name="query"/> occurs in <paramref name="text"/>, from the start and not overlapping, with
    /// the line of each.
    /// </summary>
    /// <remarks>
    /// The matching follows the find in a document (Polhem.Markdown's <c>TextSearch</c>, which the package keeps
    /// internal): ordinal, with case ignored character by character unless <paramref name="matchCase"/>, so a match is
    /// as long as the query. A line ends at <c>\n</c>, <c>\r\n</c> or <c>\r</c>, as in the editor.
    /// </remarks>
    public static IReadOnlyList<FolderSearchMatch> FindAll(string text, string query, bool matchCase)
    {
        var matches = new List<FolderSearchMatch>();
        if (query.Length == 0 || text.Length < query.Length)
        {
            return matches;
        }
        var comparison = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var line = 1;
        var lineStart = 0;
        var scanned = 0;
        var index = text.IndexOf(query, comparison);
        while (index >= 0)
        {
            // The line breaks between the previous match and this one move the line on.
            for (; scanned < index; scanned++)
            {
                var c = text[scanned];
                if (c == '\n' || (c == '\r' && (scanned + 1 >= text.Length || text[scanned + 1] != '\n')))
                {
                    line++;
                    lineStart = scanned + 1;
                }
            }
            var lineEnd = text.IndexOfAny(['\r', '\n'], index);
            var lineText = text[lineStart..(lineEnd < 0 ? text.Length : lineEnd)];
            matches.Add(new FolderSearchMatch(index, query.Length, line, index - lineStart, lineText));
            index = text.IndexOf(query, index + query.Length, comparison);
        }
        return matches;
    }

    /// <summary>
    /// Which of <paramref name="matches"/>, found in a document's text now, is <paramref name="wanted"/>, found when the
    /// file was searched: the match at the same place, or else the first on the same line, or else the first after it,
    /// or else the last. The text may have changed in between. Returns -1 when there is no match.
    /// </summary>
    public static int Nearest(IReadOnlyList<FolderSearchMatch> matches, FolderSearchMatch wanted)
    {
        if (matches.Count == 0)
        {
            return -1;
        }
        for (var i = 0; i < matches.Count; i++)
        {
            if (matches[i].Line == wanted.Line && matches[i].Column == wanted.Column)
            {
                return i;
            }
        }
        for (var i = 0; i < matches.Count; i++)
        {
            if (matches[i].Line >= wanted.Line)
            {
                return i;
            }
        }
        return matches.Count - 1;
    }

    private static IReadOnlyList<FolderSearchMatch> SearchFile(string path, string query, bool matchCase, IReadOnlyDictionary<string, string> openTexts)
    {
        string text;
        if (openTexts.TryGetValue(path, out var open))
        {
            text = open;
        }
        else
        {
            try
            {
                text = DocumentFile.Read(path).Text;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A file removed or locked since the folder was listed is left out of the results.
                return [];
            }
        }
        return FindAll(text, query, matchCase);
    }
}
