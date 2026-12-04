using System.IO.Compression;
using System.Text;

namespace PolhemMd.UnitTests.Views;

/// <summary>Reads what a test needs from a PDF that Skia wrote.</summary>
internal static partial class PdfFile
{
    /// <summary>The text of every <c>/ToUnicode</c> table in a PDF.</summary>
    internal static List<string> ToUnicodeTables(byte[] pdf)
    {
        var text = Encoding.Latin1.GetString(pdf);
        return [.. ToUnicodeReference().Matches(text)
            .Select(m => int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture))
            .Distinct()
            .Select(number => Inflate(text, number))];
    }

    /// <summary>Checks that each entry of the cross-reference table points at its object.</summary>
    internal static void AssertOffsetsMatch(byte[] pdf)
    {
        var text = Encoding.Latin1.GetString(pdf);
        var start = int.Parse(StartXref().Match(text).Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.StartsWith("xref", text[start..], StringComparison.Ordinal);
        var entries = XrefEntry().Matches(text[start..]);
        Assert.NotEmpty(entries);
        for (var i = 0; i < entries.Count; i++)
        {
            var offset = int.Parse(entries[i].Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            Assert.StartsWith($"{i + 1} 0 obj", text[offset..], StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The characters the tables map glyphs to: the second value of a <c>bfchar</c> line and the third of a
    /// <c>bfrange</c> line. The first values are glyph numbers, which may fall anywhere.
    /// </summary>
    internal static IEnumerable<string> Targets(IEnumerable<string> tables) =>
        tables.SelectMany(t => t.Split('\n'))
            .Select(line => HexValue().Matches(line).Select(m => m.Groups[1].Value).ToList())
            .Where(values => values.Count is 2 or 3)
            .Select(values => values[^1]);

    [System.Text.RegularExpressions.GeneratedRegex(@"/ToUnicode (\d+) 0 R")]
    private static partial System.Text.RegularExpressions.Regex ToUnicodeReference();

    [System.Text.RegularExpressions.GeneratedRegex(@"startxref\s+(\d+)")]
    private static partial System.Text.RegularExpressions.Regex StartXref();

    [System.Text.RegularExpressions.GeneratedRegex(@"(\d{10}) \d{5} n")]
    private static partial System.Text.RegularExpressions.Regex XrefEntry();

    [System.Text.RegularExpressions.GeneratedRegex(@"<([0-9A-Fa-f]*)>")]
    private static partial System.Text.RegularExpressions.Regex HexValue();

    private static string Inflate(string pdf, int number)
    {
        var at = pdf.IndexOf($"\n{number} 0 obj", StringComparison.Ordinal);
        var data = pdf.IndexOf("stream\n", at, StringComparison.Ordinal) + "stream\n".Length;
        var end = pdf.IndexOf("endstream", data, StringComparison.Ordinal);
        var bytes = Encoding.Latin1.GetBytes(pdf[data..end].TrimEnd('\n', '\r'));
        using var input = new ZLibStream(new MemoryStream(bytes), CompressionMode.Decompress);
        using var output = new MemoryStream();
        input.CopyTo(output);
        return Encoding.Latin1.GetString(output.ToArray());
    }
}
