namespace PolhemMd.Views;

/// <summary>What the search panel searches (polhem-dev/polhem-md#137).</summary>
internal enum SearchScope
{
    /// <summary>Every Markdown file of the folder open as the workspace.</summary>
    Workspace,

    /// <summary>The text of every tab of the window, those outside the workspace included.</summary>
    OpenTabs,
}
