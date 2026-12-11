using Microsoft.Extensions.AI;
using Polhem.Chat;
using PolhemMd.AI;

namespace PolhemMd.Views;

/// <summary>
/// One document's side of the AI chat: its conversation, and what was sent from it. A reply goes on while another
/// document shows in the chat panel, and the edits it proposes go to this document.
/// </summary>
internal sealed class ChatSession(IDocumentHost host, WebPageTool webPages)
{
    /// <summary>The document the conversation is about.</summary>
    public IDocumentHost Host { get; } = host;

    /// <summary>The conversation, or <see langword="null"/> while no model is connected.</summary>
    public ChatRunner? Runner { get; set; }

    /// <summary>The document's file, under which the conversation is kept, or <see langword="null"/> while it has none.</summary>
    public string? DocumentPath { get; set; }

    /// <summary>The selection the latest prompt carried, where proposed edits are looked for first.</summary>
    public (int Start, int Length)? SentRange { get; set; }

    /// <summary>The tool through which the model proposes edits to this document.</summary>
    public AIFunction ProposeEdits { get; set; } = null!;

    /// <summary>The web pages the user gave in this conversation, which the model may read.</summary>
    public WebPageTool WebPages { get; } = webPages;
}
