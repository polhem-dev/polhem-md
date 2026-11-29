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

    /// <summary>Shows edits the model proposed for the user to accept or reject.</summary>
    void ShowProposedEdits(EditPlan plan);
}
