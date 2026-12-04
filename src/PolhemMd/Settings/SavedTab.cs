namespace PolhemMd.Settings;

/// <summary>
/// A tab open when the app last quit: its document, by the one of its file, its GitHub file or its web address that it
/// had, and whether it showed the preview beside the editor.
/// </summary>
internal sealed class SavedTab : SavedDocument
{
    /// <summary>Whether the tab showed the preview beside the editor in Edit.</summary>
    public bool SplitPreview { get; set; } = true;
}
