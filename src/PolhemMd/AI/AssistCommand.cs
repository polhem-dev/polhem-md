namespace PolhemMd.AI;

/// <summary>A command the editor and the chat offer: an instruction for the model, and the model it runs on.</summary>
/// <param name="Name">The name the lists show, in the interface language for a built-in command.</param>
/// <param name="Prompt">The instruction sent with the text.</param>
/// <param name="ModelId">The model the command runs on in the editor, or <see langword="null"/> for the default model.</param>
/// <param name="IsBuiltIn">Whether the app provides the command, rather than the user.</param>
/// <param name="Slug">The English name of a built-in command, typed after a slash in any language; <see langword="null"/> to use the name.</param>
internal sealed record AssistCommand(string Name, string Prompt, string? ModelId = null, bool IsBuiltIn = false, string? Slug = null)
{
    /// <summary>The name typed after a slash in the chat, which can hold no white space.</summary>
    public string SlashName => string.Join('-', (Slug ?? Name).TrimStart('/').Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();
}
