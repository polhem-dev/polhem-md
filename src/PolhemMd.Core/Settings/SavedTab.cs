namespace PolhemMd.Settings;

/// <summary>
/// A tab open when the app last quit: its document, by the one of its file, its GitHub file or its web address that it
/// had, whether it showed the preview beside the editor, and whether it was the preview tab.
/// </summary>
internal sealed class SavedTab : SavedDocument
{
    /// <summary>Whether the tab showed the preview beside the editor in Edit.</summary>
    public bool SplitPreview { get; set; } = true;

    /// <summary>Whether the tab was the window's preview tab, whose place the next file clicked takes.</summary>
    public bool Preview { get; set; }
}
