using PolhemMd.Localization;
using PolhemMd.Settings;

namespace PolhemMd.AI;

/// <summary>The commands offered for a selection and in the chat: the built-in ones, then the user's own.</summary>
internal static class CommandLibrary
{
    /// <summary>
    /// The built-in commands, named in the interface language. Their instructions stay in English, as the model reads
    /// them; Translate turns text into the interface language, and text already in it into English.
    /// </summary>
    public static IReadOnlyList<AssistCommand> BuiltIn =>
    [
        Command(nameof(Strings.Cmd_Polish), "Polish", "Polish the writing: make it clearer and smoother, keeping the meaning, the tone and the language."),
        Command(nameof(Strings.Cmd_Shorten), "Shorten", "Make the text shorter, keeping what matters."),
        Command(nameof(Strings.Cmd_Expand), "Expand", "Expand the text with more detail and explanation, in the same tone and language."),
        Command(nameof(Strings.Cmd_Translate), "Translate", TranslatePrompt(Loc.Language)),
        Command(nameof(Strings.Cmd_FixGrammar), "Fix Grammar", "Fix spelling, grammar and punctuation only, changing as little as possible."),
        Command(nameof(Strings.Cmd_MakeTable), "Make a Table", "Turn the text into a Markdown table."),
    ];

    /// <summary>The instruction of Translate for an interface language.</summary>
    internal static string TranslatePrompt(string language) => language switch
    {
        "zh-Hant" => "If the text is in Traditional Chinese, translate it into English; otherwise translate it into Traditional Chinese.",
        "zh-Hans" => "If the text is in Simplified Chinese, translate it into English; otherwise translate it into Simplified Chinese.",
        "ja" => "If the text is in Japanese, translate it into English; otherwise translate it into Japanese.",
        _ => "If the text is in English, translate it into Traditional Chinese; otherwise translate it into English.",
    };

    private static AssistCommand Command(string key, string slug, string prompt) => new(Loc.T(key), prompt, IsBuiltIn: true, Slug: slug);

    /// <summary>The built-in commands, then each of the user's that has a name and a prompt.</summary>
    public static IReadOnlyList<AssistCommand> All(AppSettings settings) =>
    [
        .. BuiltIn,
        .. settings.Commands
            .Where(c => !string.IsNullOrWhiteSpace(c.Name) && !string.IsNullOrWhiteSpace(c.Prompt))
            .Select(c => new AssistCommand(c.Name.Trim(), c.Prompt.Trim(), c.ModelId)),
    ];

    /// <summary>
    /// The commands whose name, or English name for a built-in one, contains the text, those starting with it first;
    /// all of them for no text.
    /// </summary>
    public static IReadOnlyList<AssistCommand> Match(IReadOnlyList<AssistCommand> commands, string? text)
    {
        var query = text?.Trim() ?? string.Empty;
        if (query.Length == 0)
        {
            return commands;
        }
        return
        [
            .. commands.Where(c => StartsWith(c, query)),
            .. commands.Where(c => !StartsWith(c, query) && Contains(c, query)),
        ];
    }

    private static bool StartsWith(AssistCommand command, string query) =>
        command.Name.StartsWith(query, StringComparison.OrdinalIgnoreCase)
        || (command.Slug?.StartsWith(query, StringComparison.OrdinalIgnoreCase) ?? false);

    private static bool Contains(AssistCommand command, string query) =>
        command.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
        || (command.Slug?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false);
}
