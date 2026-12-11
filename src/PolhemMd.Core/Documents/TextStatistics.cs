using System.Text;

namespace PolhemMd.Documents;

/// <summary>Counts for the status bar.</summary>
internal static class TextStatistics
{
    /// <summary>
    /// Counts words as a writer would: a run of letters or digits is one word, and each Chinese, Japanese or Korean
    /// character is one word, as those languages do not separate words with spaces.
    /// </summary>
    public static int CountWords(string text)
    {
        var count = 0;
        var inWord = false;
        foreach (var rune in text.EnumerateRunes())
        {
            if (IsCjk(rune))
            {
                count++;
                inWord = false;
            }
            else if (Rune.IsLetterOrDigit(rune) || (inWord && (rune.Value is '\'' or '’' or '-' or '_')))
            {
                if (!inWord)
                {
                    count++;
                    inWord = true;
                }
            }
            else
            {
                inWord = false;
            }
        }
        return count;
    }

    private static bool IsCjk(Rune rune) => rune.Value switch
    {
        >= 0x3040 and <= 0x30FF => true,   // Hiragana, Katakana
        >= 0x3400 and <= 0x4DBF => true,   // CJK Extension A
        >= 0x4E00 and <= 0x9FFF => true,   // CJK Unified Ideographs
        >= 0xAC00 and <= 0xD7AF => true,   // Hangul syllables
        >= 0xF900 and <= 0xFAFF => true,   // CJK Compatibility Ideographs
        >= 0x20000 and <= 0x3134F => true, // CJK Extensions B to G
        _ => false,
    };
}
