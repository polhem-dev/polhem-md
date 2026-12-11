using PolhemMd.Localization;

namespace PolhemMd.Updates;

/// <summary>
/// The part of a release's notes in one interface language. The notes are the version's section of the English
/// changelog, followed by the same section of each translated changelog under a heading of the language's own name,
/// such as <c>## 繁體中文</c>; the Publish step of <c>release.yml</c> writes them so.
/// </summary>
internal static class ReleaseNotes
{
    /// <summary>
    /// The notes under the heading of the language, or the English notes before the first such heading when the release
    /// has none in that language, as releases published before the notes were translated.
    /// </summary>
    /// <param name="notes">The release's notes, as Markdown.</param>
    /// <param name="languageName">The language's own name, as <see cref="Loc.Languages"/> gives it.</param>
    public static string For(string notes, string languageName)
    {
        var sections = new Dictionary<string, List<string>>(StringComparer.Ordinal) { [""] = [] };
        var current = sections[""];
        foreach (var line in notes.ReplaceLineEndings("\n").Split('\n'))
        {
            if (HeadingOf(line) is { } language)
            {
                current = sections[language] = [];
                continue;
            }
            current.Add(line);
        }
        var chosen = sections.TryGetValue(languageName, out var lines) ? lines : sections[""];
        return string.Join('\n', chosen).Trim();
    }

    /// <summary>The language a line heads, when it is <c>## </c> and the own name of a language the app is translated into.</summary>
    private static string? HeadingOf(string line)
    {
        if (!line.StartsWith("## ", StringComparison.Ordinal))
        {
            return null;
        }
        var name = line[3..].Trim();
        return Loc.Languages.Any(l => string.Equals(l.Name, name, StringComparison.Ordinal)) ? name : null;
    }
}
