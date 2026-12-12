namespace PolhemMd.Settings;

/// <summary>
/// The list of workspaces opened lately, the latest first, and the short names the welcome page and File > Open Recent
/// show them by (polhem-dev/polhem-md#138).
/// </summary>
internal static class RecentWorkspaceList
{
    /// <summary>How many workspaces the list keeps; the one opened longest ago goes first.</summary>
    internal const int MaxKept = 10;

    /// <summary>Puts the workspace at the top of the list, taking it out from further down, and keeps the latest ones.</summary>
    public static void Add(List<SavedWorkspace> list, SavedWorkspace workspace)
    {
        list.RemoveAll(w => w.IsSamePlace(workspace));
        list.Insert(0, workspace);
        if (list.Count > MaxKept)
        {
            list.RemoveRange(MaxKept, list.Count - MaxKept);
        }
    }

    /// <summary>Takes the workspace out of the list. Returns whether it was there.</summary>
    public static bool Remove(List<SavedWorkspace> list, SavedWorkspace workspace) => list.RemoveAll(w => w.IsSamePlace(workspace)) > 0;

    /// <summary>
    /// The names the workspaces are shown by: the folder's or the repository's name, and in grey the least that tells it
    /// apart. For a folder that is its parent folder, with more of the path only where two would read the same; for a
    /// Drive folder "Google Drive"; for a repository its owner, with the branch when it is not the default one.
    /// </summary>
    public static List<(string Name, string Detail)> Labels(IReadOnlyList<SavedWorkspace> workspaces)
    {
        var depths = Enumerable.Repeat(1, workspaces.Count).ToArray();
        var labels = workspaces.Select((w, i) => Label(w, depths[i], out _)).ToList();
        var changed = true;
        while (changed)
        {
            changed = false;
            foreach (var same in Enumerable.Range(0, labels.Count).GroupBy(i => labels[i]).Where(g => g.Count() > 1))
            {
                foreach (var i in same)
                {
                    var deeper = Label(workspaces[i], depths[i] + 1, out var exhausted);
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

    /// <summary>The workspace's full path, its repository and branch, or the Drive folder's name, which a tooltip shows.</summary>
    public static string FullName(SavedWorkspace workspace)
    {
        if (workspace.DriveFolderId is not null)
        {
            return $"{workspace.DriveFolderName} — {DriveLabel}";
        }
        if (workspace.StoredFolderBookmark is not null)
        {
            return workspace.StoredFolderName ?? string.Empty;
        }
        return workspace.FullName is { } name ? $"{name} ({workspace.Branch})" : workspace.Folder ?? string.Empty;
    }

    /// <summary>What names a Drive folder's place, in the grey detail of a recent workspace; a product name, not translated.</summary>
    private const string DriveLabel = "Google Drive";

    private static (string Name, string Detail) Label(SavedWorkspace workspace, int depth, out bool exhausted)
    {
        exhausted = true;
        if (workspace.DriveFolderId is not null)
        {
            return (workspace.DriveFolderName ?? workspace.DriveFolderId, DriveLabel);
        }
        if (workspace.StoredFolderBookmark is not null)
        {
            // A folder handed over without a path has no parent folders to tell two of the same name apart.
            return (workspace.StoredFolderName ?? string.Empty, string.Empty);
        }
        if (workspace.FullName is not null)
        {
            var branch = workspace.OnDefaultBranch || workspace.Branch is null ? string.Empty : $" · {workspace.Branch}";
            return (workspace.Repository!, workspace.Owner + branch);
        }
        var folder = Path.TrimEndingDirectorySeparator(workspace.Folder ?? string.Empty);
        var parents = (Path.GetDirectoryName(folder) ?? string.Empty).Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
        exhausted = depth > parents.Length;
        return (Path.GetFileName(folder), string.Join(Path.DirectorySeparatorChar, parents.TakeLast(Math.Min(depth, parents.Length))));
    }
}
