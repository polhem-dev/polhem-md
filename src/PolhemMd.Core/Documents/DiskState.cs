namespace PolhemMd.Documents;

/// <summary>What <see cref="MarkdownDocument.CheckDisk"/> found.</summary>
internal enum DiskState
{
    /// <summary>The file holds what the document last read or wrote.</summary>
    Unchanged,

    /// <summary>Another program wrote different text to the file.</summary>
    Changed,

    /// <summary>The file was deleted or moved away.</summary>
    Missing,
}
