using PolhemMd.Documents;

namespace PolhemMd.Workspaces;

/// <summary>
/// What a window has open in its explorer: a folder on this computer, a folder on Google Drive or a branch of a GitHub
/// repository, one at a time (polhem-dev/polhem-md#133). Documents from elsewhere still open in the window's tabs; they
/// are only not part of it.
/// </summary>
internal abstract record Workspace
{
    /// <summary>The name the explorer's header shows.</summary>
    public abstract string Name { get; }

    /// <summary>How the window's title names the workspace after the document's name: by default its name.</summary>
    public virtual string Title => Name;

    /// <summary>Whether the document is one of the workspace's files.</summary>
    public abstract bool Contains(MarkdownDocument document);

    /// <summary>
    /// Whether <paramref name="other"/> is the same folder or the same repository, whatever its branch: opening it is not
    /// replacing this workspace.
    /// </summary>
    public abstract bool IsSamePlace(Workspace? other);
}
