namespace PolhemMd.Settings;

/// <summary>How wide the preview's column of text grows: the same in Read, beside the editor, in the editor and in an export.</summary>
internal enum ReadingWidth
{
    /// <summary>A comfortable reading width, the default.</summary>
    Standard,

    /// <summary>A wider column, about as wide as a README on a repository's page on the web.</summary>
    Wide,

    /// <summary>The whole width of the pane, less the column's side padding.</summary>
    Full,
}
