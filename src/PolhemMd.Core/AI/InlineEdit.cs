using Microsoft.Extensions.AI;

namespace PolhemMd.AI;

/// <summary>
/// What a command run on a passage of the document needs: the range it applies to, the request sent to the model, and
/// the model's reply made into the text that replaces the range.
/// </summary>
internal static class InlineEdit
{
    public const string Instructions = """
        You are a writing assistant inside Polhem MD, a Markdown reader and editor. The user gives an instruction and a passage of
        their Markdown document. Reply with only the text that replaces the passage: no explanation, no greeting, no
        quotation marks, and no code fence around it unless the passage itself is a code block. Keep the Markdown syntax
        that still applies. Unless the instruction asks for another language, write in the passage's language.
        """;

    /// <summary>
    /// The range a command applies to: the selection, or with none the paragraph around the caret, without the line
    /// breaks around it. Returns <see langword="null"/> when the caret is on a blank line with nothing to apply to.
    /// </summary>
    public static (int Start, int Length)? Target(string text, int selectionStart, int selectionLength, int caret)
    {
        if (selectionLength > 0)
        {
            return (selectionStart, selectionLength);
        }
        var offset = Math.Clamp(caret, 0, text.Length);
        var start = LineStart(text, offset);
        if (IsBlank(text, start))
        {
            return null;
        }
        while (start > 0)
        {
            var previous = LineStart(text, start - 1);
            if (IsBlank(text, previous))
            {
                break;
            }
            start = previous;
        }
        var end = LineEnd(text, offset);
        while (end < text.Length)
        {
            var next = end + 1;
            if (next >= text.Length || IsBlank(text, next))
            {
                break;
            }
            end = LineEnd(text, next);
        }
        if (end > start && text[end - 1] == '\r')
        {
            end--;
        }
        return (start, end - start);
    }

    /// <summary>The messages for a command: the instruction with the passage, and the document's name as background.</summary>
    public static List<ChatMessage> Request(string instruction, string passage, string documentName) =>
    [
        new(ChatRole.System, Instructions),
        new(ChatRole.User, $"""
            Instruction: {instruction.Trim()}

            The passage, from the document "{documentName}", is between the lines of five dashes:
            -----
            {passage}
            -----
            """),
    ];

    /// <summary>
    /// The model's reply as the text that replaces the passage: without a code fence the model wrapped it in when the
    /// passage had none, and with the white space the passage starts and ends with.
    /// </summary>
    public static string Replacement(string passage, string reply)
    {
        var text = reply.Trim();
        if (!passage.TrimStart().StartsWith("```", StringComparison.Ordinal) && text.StartsWith("```", StringComparison.Ordinal)
            && text.EndsWith("```", StringComparison.Ordinal) && text.IndexOf('\n') is var firstBreak and > 0
            && text.LastIndexOf('\n') is var lastBreak && lastBreak > firstBreak)
        {
            text = text[(firstBreak + 1)..lastBreak].Trim();
        }
        // Some models repeat the lines the request put around the passage.
        if (text.StartsWith("-----\n", StringComparison.Ordinal) && text.EndsWith("\n-----", StringComparison.Ordinal) && text.Length > 12)
        {
            text = text[6..^6].Trim();
        }
        var leading = passage[..(passage.Length - passage.TrimStart().Length)];
        var trailing = passage[passage.TrimEnd().Length..];
        return passage.Trim().Length == 0 ? text : leading + text + trailing;
    }

    private static int LineStart(string text, int offset)
    {
        var index = offset == 0 ? -1 : text.LastIndexOf('\n', offset - 1);
        return index + 1;
    }

    private static int LineEnd(string text, int offset)
    {
        var index = text.IndexOf('\n', offset);
        return index < 0 ? text.Length : index;
    }

    private static bool IsBlank(string text, int lineStart) =>
        text.AsSpan(lineStart, LineEnd(text, lineStart) - lineStart).IsWhiteSpace();
}
