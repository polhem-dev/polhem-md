namespace PolhemMd.Settings;

/// <summary>A window open when the app last quit, which the next run opens again.</summary>
internal sealed class SavedWindow
{
    /// <summary>Whether the window was in Read or Edit.</summary>
    public DocumentMode Mode { get; set; } = DocumentMode.Read;

    /// <summary>The documents of its tabs, in order.</summary>
    public List<SavedTab> Tabs { get; set; } = [];

    /// <summary>The place in <see cref="Tabs"/> of the tab that was shown.</summary>
    public int ActiveTab { get; set; }
}
