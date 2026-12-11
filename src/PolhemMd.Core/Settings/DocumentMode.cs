namespace PolhemMd.Settings;

/// <summary>What a document window is for: reading its document, or editing its documents in tabs.</summary>
internal enum DocumentMode
{
    /// <summary>The document alone, in a reader with its table of contents; no tabs.</summary>
    Read,

    /// <summary>The tabs, each with the editor, and the preview beside it when the tab asks for it.</summary>
    Edit,
}
