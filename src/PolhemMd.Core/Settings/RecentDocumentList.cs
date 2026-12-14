namespace PolhemMd.Settings;

/// <summary>The list of documents opened lately, the latest first, and the names File > Open Recent shows them by.</summary>
internal static class RecentDocumentList
{
    /// <summary>How many documents the list keeps; the one opened longest ago goes first.</summary>
    internal const int MaxKept = 10;

    /// <summary>Puts the document at the top of the list, taking it out from further down, and keeps the latest ones.</summary>
    public static void Add(List<RecentDocument> list, RecentDocument document)
    {
        list.RemoveAll(d => d.IsSamePlace(document));
        list.Insert(0, document);
        if (list.Count > MaxKept)
        {
            list.RemoveRange(MaxKept, list.Count - MaxKept);
        }
    }

    /// <summary>Takes the document out of the list. Returns whether it was there.</summary>
    public static bool Remove(List<RecentDocument> list, SavedDocument document) => list.RemoveAll(d => d.IsSamePlace(document)) > 0;

    /// <summary>
    /// The names the menu shows the documents by: a document with a front matter title by its title, else a file by its
    /// name, a GitHub file by its name and repository, with the branch when it is not the default one, and a web document
    /// by its file name and site. Where two would read the same, each adds as much of its folder as tells them apart.
    /// </summary>
    public static List<string> Labels(IReadOnlyList<RecentDocument> documents)
    {
        var depths = new int[documents.Count];
        var labels = documents.Select((d, i) => Label(d, depths[i], out _)).ToList();
        var changed = true;
        while (changed)
        {
            changed = false;
            foreach (var same in Enumerable.Range(0, labels.Count).GroupBy(i => labels[i], StringComparer.Ordinal).Where(g => g.Count() > 1))
            {
                foreach (var i in same)
                {
                    var deeper = Label(documents[i], depths[i] + 1, out var exhausted);
                    if (!exhausted)
                    {
                        depths[i]++;
                        labels[i] = deeper;
                        changed = true;
                    }
                }
            }
        }
        return labels;
    }

    /// <summary>The document's full path or address, which its menu item's tooltip shows.</summary>
    public static string FullName(SavedDocument document)
    {
        if (document.GitHubFile is { } file)
        {
            return $"{file.FullName}/{file.Path} ({file.Branch})";
        }
        if (document.DriveFileId is not null)
        {
            return $"Google Drive: {document.DriveFileName}";
        }
        if (document.StoredBookmark is not null)
        {
            return document.StoredName ?? string.Empty;
        }
        return document.Path ?? document.Address?.ToString() ?? string.Empty;
    }

    /// <summary>
    /// The document's name with the last <paramref name="depth"/> folders of its path; <paramref name="exhausted"/> is
    /// set when the path has fewer folders than that.
    /// </summary>
    private static string Label(RecentDocument document, int depth, out bool exhausted)
    {
        exhausted = false;
        if (document.DriveFileId is not null)
        {
            // A Drive file is known by its ID, not a path, so there is no folder to tell two of the same name apart.
            exhausted = depth > 0;
            return $"{document.Title ?? document.DriveFileName} — Google Drive";
        }
        if (document.StoredBookmark is not null)
        {
            // A file handed without a path has no folder to tell two of the same name apart either.
            exhausted = depth > 0;
            return document.Title ?? document.StoredName ?? string.Empty;
        }
        if (document.GitHubFile is { } file)
        {
            var folders = file.Path.Split('/')[..^1];
            exhausted = depth > folders.Length;
            var place = file.FullName + string.Concat(folders.TakeLast(Math.Min(depth, folders.Length)).Select(f => "/" + f));
            var branch = document.OnDefaultBranch ? string.Empty : $" ({file.Branch})";
            return $"{document.Title ?? file.Name} — {place}{branch}";
        }
        if (document.Path is { } path)
        {
            var name = document.Title ?? Path.GetFileName(path);
            var folders = (Path.GetDirectoryName(path) ?? string.Empty)
                .Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
            exhausted = depth > folders.Length;
            var taken = Math.Min(depth, folders.Length);
            return taken == 0 ? name : $"{name} — {string.Join(Path.DirectorySeparatorChar, folders.TakeLast(taken))}";
        }
        if (document.Address is { } address)
        {
            // A web document is known by its file name and site, as an address is too long to read in a list.
            var folders = address.Segments[..^1].Select(s => Uri.UnescapeDataString(s.Trim('/'))).Where(s => s.Length > 0).ToArray();
            exhausted = depth > folders.Length;
            var place = address.Host + string.Concat(folders.TakeLast(Math.Min(depth, folders.Length)).Select(f => "/" + f));
            var name = document.Title ?? (address.Segments.Length > 1 ? Documents.RemoteAddress.DisplayName(address) : null);
            return name is null ? place : $"{name} — {place}";
        }
        exhausted = depth > 0;
        return document.Title ?? string.Empty;
    }
}
