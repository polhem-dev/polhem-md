namespace PolhemMd.Settings;

/// <summary>A prompt the user saved to run on a selection, or to put in the chat, optionally with a model of its own.</summary>
internal sealed class CustomCommand
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string Name { get; set; } = string.Empty;

    /// <summary>What to do with the text, such as "Rewrite this for a newsletter".</summary>
    public string Prompt { get; set; } = string.Empty;

    /// <summary>The model the command runs on in the editor, or <see langword="null"/> for the default model.</summary>
    public string? ModelId { get; set; }
}
