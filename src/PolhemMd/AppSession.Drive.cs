using Avalonia.Threading;
using PolhemMd.Localization;
using PolhemMd.Views;

namespace PolhemMd;

/// <summary>The app's connection to Google Drive, and the Drive documents open in its windows.</summary>
internal sealed partial class AppSession
{
    /// <summary>The texts of the Google Drive files open in any window with changes not yet uploaded, by Drive ID.</summary>
    public IReadOnlyDictionary<string, string> UnsavedDriveTexts()
    {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var view in AllDocuments())
        {
            if (view.Document.Drive is { } drive && view.Document.IsDirty)
            {
                texts[drive.File.Id] = view.Document.Text;
            }
        }
        return texts;
    }

    /// <summary>The tab that has the Google Drive file open, in any window.</summary>
    public DocumentView? FindDriveDocument(string fileId) =>
        AllDocuments().FirstOrDefault(v => v.Document.Drive?.File.Id == fileId);

    /// <summary>Shows the tab that has the Google Drive file open, in any window, and returns whether there is one.</summary>
    public bool ShowOpenDriveDocument(string fileId) => Show(FindDriveDocument(fileId));

}
