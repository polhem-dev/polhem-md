using PolhemMd.Folders;
using PolhemMd.Views;

namespace PolhemMd;

/// <summary>The documents open in the session's frames, found and shown wherever they are.</summary>
internal abstract partial class AppSessionBase
{
    /// <summary>The views of every document open, in every frame.</summary>
    protected abstract IEnumerable<DocumentView> AllDocuments();

    /// <summary>Whether a document open in any frame has changes that closing the app now would lose.</summary>
    public bool HasChangesToLose() => AllDocuments().Any(v => v.WouldLoseChanges);

    /// <summary>The view that has the file open, in any frame.</summary>
    public DocumentView? FindDocument(string fullPath) =>
        AllDocuments().FirstOrDefault(v => v.DocumentPath is { } p && FilePaths.AreEqual(p, fullPath));

    /// <summary>The view that has the GitHub file open to edit, in any frame.</summary>
    public DocumentView? FindDocument(GitHub.GitHubFile file) =>
        AllDocuments().FirstOrDefault(v => v.Document.GitHub?.File == file);

    /// <summary>The view that has the Google Drive file open, in any frame.</summary>
    public DocumentView? FindDriveDocument(string fileId) =>
        AllDocuments().FirstOrDefault(v => v.Document.Drive?.File.Id == fileId);

    /// <summary>Shows the view that has the file open, in any frame, and returns whether there is one.</summary>
    public bool ShowOpenDocument(string fullPath) => Show(FindDocument(fullPath));

    /// <summary>Shows the view that has the GitHub file open, in any frame, and returns whether there is one.</summary>
    public bool ShowOpenDocument(GitHub.GitHubFile file) => Show(FindDocument(file));

    /// <summary>Shows the view that has the Google Drive file open, in any frame, and returns whether there is one.</summary>
    public bool ShowOpenDriveDocument(string fileId) => Show(FindDriveDocument(fileId));

    /// <summary>Shows the view in its frame, and brings the frame to the front; returns whether there was a view.</summary>
    protected static bool Show(DocumentView? view)
    {
        if (view is null)
        {
            return false;
        }
        view.Frame.ShowTab(view);
        view.Frame.Activate();
        return true;
    }

    /// <summary>
    /// Shows the view that has the web document open, in any frame, or else opens it in the workbench
    /// <paramref name="target"/> gives: in the preview tab when <paramref name="preview"/> is set, as for a link in a
    /// document, and else in a tab of its own.
    /// </summary>
    protected async Task OpenAddressInAsync(Uri address, Func<DocumentWorkbench> target, bool preview)
    {
        var file = Documents.RemoteAddress.ToFile(address);
        if (AllDocuments().FirstOrDefault(v => v.Document.Address == file) is { } open)
        {
            if (!preview)
            {
                open.IsPreview = false;
            }
            Show(open);
            return;
        }
        await target().OpenInTabAsync(preview, view => view.LoadAddressAsync(file));
    }

    /// <summary>The texts of the files open in any frame with changes not yet saved, by full path.</summary>
    public IReadOnlyDictionary<string, string> UnsavedTexts()
    {
        var texts = new Dictionary<string, string>(OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase);
        foreach (var view in AllDocuments())
        {
            if (view.DocumentPath is { } path && view.Document.IsDirty)
            {
                texts[Path.GetFullPath(path)] = view.Document.Text;
            }
        }
        return texts;
    }

    /// <summary>The texts of the Google Drive files open in any frame with changes not yet uploaded, by Drive ID.</summary>
    public IReadOnlyDictionary<string, string> UnsavedDriveTexts()
    {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var document in AllDocuments().Select(view => view.Document))
        {
            if (document.Drive is { } drive && document.IsDirty)
            {
                texts[drive.File.Id] = document.Text;
            }
        }
        return texts;
    }

    /// <summary>Called by a frame when one of its documents opened, closed or shows something else.</summary>
    internal virtual void OnDocumentsChanged()
    {
    }
}
