using PolhemMd.Settings;

namespace PolhemMd.AI;

/// <summary>The commands offered for a selection and in the chat: the built-in ones, then the user's own.</summary>
internal static class CommandLibrary
{
    public static IReadOnlyList<AssistCommand> BuiltIn { get; } =
    [
        new("Polish", "Polish the writing: make it clearer and smoother, keeping the meaning, the tone and the language.", IsBuiltIn: true),
        new("Shorten", "Make the text shorter, keeping what matters.", IsBuiltIn: true),
        new("Expand", "Expand the text with more detail and explanation, in the same tone and language.", IsBuiltIn: true),
        new("Translate", "If the text is in Chinese, translate it into English; otherwise translate it into Traditional Chinese.", IsBuiltIn: true),
        new("Fix Grammar", "Fix spelling, grammar and punctuation only, changing as little as possible.", IsBuiltIn: true),
        new("Make a Table", "Turn the text into a Markdown table.", IsBuiltIn: true),
    ];

    /// <summary>The built-in commands, then each of the user's that has a name and a prompt.</summary>
    public static IReadOnlyList<AssistCommand> All(AppSettings settings) =>
    [
        .. BuiltIn,
        .. settings.Commands
            .Where(c => !string.IsNullOrWhiteSpace(c.Name) && !string.IsNullOrWhiteSpace(c.Prompt))
            .Select(c => new AssistCommand(c.Name.Trim(), c.Prompt.Trim(), c.ModelId)),
    ];

    /// <summary>The commands whose name contains the text, those starting with it first; all of them for no text.</summary>
    public static IReadOnlyList<AssistCommand> Match(IReadOnlyList<AssistCommand> commands, string? text)
    {
        var query = text?.Trim() ?? string.Empty;
        if (query.Length == 0)
        {
            return commands;
        }
        return
        [
            .. commands.Where(c => c.Name.StartsWith(query, StringComparison.OrdinalIgnoreCase)),
            .. commands.Where(c => !c.Name.StartsWith(query, StringComparison.OrdinalIgnoreCase)
                && c.Name.Contains(query, StringComparison.OrdinalIgnoreCase)),
        ];
    }
}
