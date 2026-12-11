using PolhemMd.AI;

namespace PolhemMd.Views;

/// <summary>What the chat panel reads from and shows in the document beside it.</summary>
internal interface IDocumentHost
{
    /// <summary>The document's text as the user has it now.</summary>
    string Text { get; }

    /// <summary>The selected range of the text, empty when nothing is selected.</summary>
    (int Start, int Length) Selection { get; }

    string DocumentName { get; }

    /// <summary>The document's file, or <see langword="null"/> while it has never been saved.</summary>
    string? DocumentPath { get; }

    /// <summary>Whether the document is shown to read only, as one from the web is, so no edit can be proposed for it.</summary>
    bool IsReadOnly { get; }

    /// <summary>
    /// Whether the document is being read, in Read, where the chat summarizes and discusses it but proposes no edits.
    /// </summary>
    bool IsReading { get; }

    /// <summary>Whether the document is a Google Drive file, whose content the user is told once goes to the model.</summary>
    bool IsOnGoogleDrive { get; }

    /// <summary>The other documents the user included in the chat, with their text as it is now.</summary>
    IReadOnlyList<ReferenceDocument> ReferenceDocuments();

    /// <summary>Shows edits the model proposed for the user to accept or reject.</summary>
    void ShowProposedEdits(EditPlan plan);
}
