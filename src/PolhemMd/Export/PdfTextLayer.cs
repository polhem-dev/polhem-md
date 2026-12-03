using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace PolhemMd.Export;

/// <summary>
/// Repairs the text a PDF viewer finds and copies, which some CJK fonts write wrongly: characters such as 一, 人 and 心
/// come out as the Kangxi radicals drawn with the same glyph (U+2F00 to U+2FDF), so searching the PDF for them fails.
/// </summary>
/// <remarks>
/// The PDF maps each glyph back to text through the font's <c>/ToUnicode</c> table, which Skia builds from the font's
/// character map. PingFang, the CJK font macOS draws with, maps the radical and the ideograph to one glyph, and the
/// radical is the one written. Each radical is replaced by its compatibility form, the ideograph, which is what a
/// document means in practice. Only the <c>/ToUnicode</c> streams change; the drawn glyphs stay as they are.
/// </remarks>
internal static partial class PdfTextLayer
{
    /// <summary>
    /// Returns <paramref name="pdf"/> with the radicals in its <c>/ToUnicode</c> tables written as ideographs, or the same
    /// array when there is nothing to change. A file laid out other than as Skia writes it is returned unchanged.
    /// </summary>
    public static byte[] RepairRadicals(byte[] pdf)
    {
        if (!TryReadObjects(pdf, out var objects, out var xrefStart))
        {
            return pdf;
        }
        var latin = Encoding.Latin1.GetString(pdf);
        var tables = ToUnicodeReference().Matches(latin).Select(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).ToHashSet();
        var replaced = new Dictionary<int, byte[]>();
        foreach (var number in tables)
        {
            if (objects.TryGetValue(number, out var span) && RepairObject(pdf.AsSpan(span.Start, span.Length)) is { } repaired)
            {
                replaced[number] = repaired;
            }
        }
        return replaced.Count == 0 ? pdf : Rewrite(pdf, objects, xrefStart, replaced);
    }

    /// <summary>Whether a character is a radical that stands for an ideograph drawn the same.</summary>
    private static bool IsRadical(char c) => c is (>= '⼀' and <= '⿟') or (>= '⺀' and <= '⻿');

    /// <summary>Finds each object's bytes through the cross-reference table, which Skia writes in the classic form.</summary>
    private static bool TryReadObjects(byte[] pdf, out Dictionary<int, (int Start, int Length)> objects, out int xrefStart)
    {
        objects = [];
        xrefStart = 0;
        var tail = Encoding.Latin1.GetString(pdf, Math.Max(0, pdf.Length - 64), Math.Min(64, pdf.Length));
        if (StartXref().Match(tail) is not { Success: true } start
            || !int.TryParse(start.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out xrefStart)
            || xrefStart <= 0 || xrefStart >= pdf.Length)
        {
            return false;
        }
        var table = Encoding.Latin1.GetString(pdf, xrefStart, pdf.Length - xrefStart);
        if (XrefTable().Match(table) is not { Success: true } xref)
        {
            return false;
        }
        var first = int.Parse(xref.Groups[1].Value, CultureInfo.InvariantCulture);
        var entries = XrefEntry().Matches(xref.Groups[3].Value);
        var starts = new List<(int Number, int Offset)>();
        for (var i = 0; i < entries.Count; i++)
        {
            if (entries[i].Groups[2].Value == "n")
            {
                starts.Add((first + i, int.Parse(entries[i].Groups[1].Value, CultureInfo.InvariantCulture)));
            }
        }
        starts.Sort((a, b) => a.Offset.CompareTo(b.Offset));
        for (var i = 0; i < starts.Count; i++)
        {
            var end = i + 1 < starts.Count ? starts[i + 1].Offset : xrefStart;
            if (starts[i].Offset <= 0 || end <= starts[i].Offset || end > xrefStart)
            {
                return false;
            }
            objects[starts[i].Number] = (starts[i].Offset, end - starts[i].Offset);
        }
        return objects.Count > 0;
    }

    /// <summary>The object with its table repaired, or <see langword="null"/> when it has no radical or cannot be read.</summary>
    private static byte[]? RepairObject(ReadOnlySpan<byte> body)
    {
        var text = Encoding.Latin1.GetString(body);
        var streamAt = text.IndexOf("stream", StringComparison.Ordinal);
        var endAt = text.LastIndexOf("endstream", StringComparison.Ordinal);
        if (streamAt < 0 || endAt <= streamAt)
        {
            return null;
        }
        var dictionary = text[..streamAt];
        var dataStart = streamAt + "stream".Length;
        dataStart += text[dataStart] == '\r' ? 2 : 1;
        var dataEnd = endAt;
        while (dataEnd > dataStart && text[dataEnd - 1] is '\n' or '\r')
        {
            dataEnd--;
        }
        var compressed = dictionary.Contains("/FlateDecode", StringComparison.Ordinal);
        if (!compressed && dictionary.Contains("/Filter", StringComparison.Ordinal))
        {
            return null;
        }
        var data = body[dataStart..dataEnd].ToArray();
        string cmap;
        try
        {
            cmap = Encoding.Latin1.GetString(compressed ? Inflate(data) : data);
        }
        catch (InvalidDataException)
        {
            return null;
        }
        if (RepairCMap(cmap) is not { } repaired)
        {
            return null;
        }
        var bytes = Encoding.Latin1.GetBytes(repaired);
        if (compressed)
        {
            bytes = Deflate(bytes);
        }
        var head = LengthEntry().Replace(dictionary, "/Length " + bytes.Length.ToString(CultureInfo.InvariantCulture), 1);
        using var output = new MemoryStream();
        output.Write(Encoding.Latin1.GetBytes(head + "stream\n"));
        output.Write(bytes);
        output.Write(Encoding.Latin1.GetBytes("\nendstream\nendobj\n"));
        return output.ToArray();
    }

    /// <summary>
    /// The CMap with every mapping to a radical written to the ideograph, its mappings all as single characters, or
    /// <see langword="null"/> when no mapping is to a radical.
    /// </summary>
    internal static string? RepairCMap(string cmap)
    {
        var first = Mappings().Match(cmap);
        if (!first.Success)
        {
            return null;
        }
        var mappings = new List<(string Source, string Target)>();
        var last = first;
        for (var block = first; block.Success; block = block.NextMatch())
        {
            last = block;
            if (block.Groups[2].Value == "bfrange")
            {
                mappings.AddRange(RangeEntry().Matches(block.Groups[3].Value).SelectMany(ExpandRange));
            }
            else
            {
                mappings.AddRange(CharEntry().Matches(block.Groups[3].Value).Select(e => (e.Groups[1].Value, Hex.Decode(e.Groups[2].Value))));
            }
        }
        if (!mappings.Any(m => m.Target.Any(IsRadical)))
        {
            return null;
        }
        return cmap[..first.Index] + WriteChars(mappings) + cmap[(last.Index + last.Length)..].TrimStart('\n');
    }

    /// <summary>
    /// The mappings of one <c>bfrange</c> entry, one per code: from one first target counting up, or from a list of
    /// targets.
    /// </summary>
    private static IEnumerable<(string Source, string Target)> ExpandRange(Match entry)
    {
        var low = Convert.ToInt32(entry.Groups[1].Value, 16);
        var high = Convert.ToInt32(entry.Groups[2].Value, 16);
        var width = entry.Groups[1].Value.Length;
        var targets = entry.Groups[3].Success
            ? Enumerable.Range(0, high - low + 1).Select(i => Hex.Offset(Hex.Decode(entry.Groups[3].Value), i)).ToList()
            : HexString().Matches(entry.Groups[4].Value).Select(m => Hex.Decode(m.Groups[1].Value)).ToList();
        for (var i = 0; i < targets.Count && low + i <= high; i++)
        {
            yield return ((low + i).ToString("X" + width, CultureInfo.InvariantCulture), targets[i]);
        }
    }

    /// <summary>The mappings as <c>bfchar</c> blocks of at most 100, with each radical written as its ideograph.</summary>
    private static string WriteChars(List<(string Source, string Target)> mappings)
    {
        var lines = new StringBuilder();
        foreach (var chunk in mappings.Chunk(100))
        {
            lines.Append(CultureInfo.InvariantCulture, $"{chunk.Length} beginbfchar\n");
            foreach (var (source, target) in chunk)
            {
                lines.Append(CultureInfo.InvariantCulture, $"<{source}> <{Hex.Encode(Ideographs(target))}>\n");
            }
            lines.Append("endbfchar\n");
        }
        return lines.ToString();
    }

    private static string Ideographs(string text) =>
        text.Any(IsRadical) ? string.Concat(text.Select(c => IsRadical(c) ? c.ToString().Normalize(NormalizationForm.FormKC) : c.ToString())) : text;

    /// <summary>Copies the file with some objects replaced, and writes the cross-reference table for the new offsets.</summary>
    private static byte[] Rewrite(byte[] pdf, Dictionary<int, (int Start, int Length)> objects, int xrefStart, Dictionary<int, byte[]> replaced)
    {
        var ordered = objects.OrderBy(o => o.Value.Start).ToList();
        using var output = new MemoryStream(pdf.Length + 1024);
        output.Write(pdf, 0, ordered[0].Value.Start);
        var offsets = new SortedDictionary<int, long>();
        foreach (var (number, (start, length)) in ordered)
        {
            offsets[number] = output.Position;
            if (replaced.TryGetValue(number, out var bytes))
            {
                output.Write(bytes);
            }
            else
            {
                output.Write(pdf, start, length);
            }
        }
        var newXref = output.Position;
        var table = Encoding.Latin1.GetString(pdf, xrefStart, pdf.Length - xrefStart);
        var trailerAt = table.IndexOf("trailer", StringComparison.Ordinal);
        var size = offsets.Keys.Max() + 1;
        var xref = new StringBuilder();
        xref.Append(CultureInfo.InvariantCulture, $"xref\n0 {size}\n0000000000 65535 f \n");
        for (var number = 1; number < size; number++)
        {
            xref.Append(offsets.TryGetValue(number, out var offset)
                ? offset.ToString("D10", CultureInfo.InvariantCulture) + " 00000 n \n"
                : "0000000000 65535 f \n");
        }
        var trailer = table[trailerAt..];
        trailer = StartXrefValue().Replace(trailer, "startxref\n" + newXref.ToString(CultureInfo.InvariantCulture), 1);
        output.Write(Encoding.Latin1.GetBytes(xref + trailer));
        return output.ToArray();
    }

    private static byte[] Inflate(byte[] data)
    {
        using var input = new ZLibStream(new MemoryStream(data), CompressionMode.Decompress);
        using var output = new MemoryStream();
        input.CopyTo(output);
        return output.ToArray();
    }

    private static byte[] Deflate(byte[] data)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(data);
        }
        return output.ToArray();
    }

    /// <summary>The hexadecimal strings of a CMap, which hold UTF-16BE text.</summary>
    private static class Hex
    {
        public static string Decode(string hex)
        {
            var bytes = Convert.FromHexString(hex.Length % 4 == 0 ? hex : hex.PadLeft(hex.Length + 4 - hex.Length % 4, '0'));
            return Encoding.BigEndianUnicode.GetString(bytes);
        }

        public static string Encode(string text) => Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(text));

        /// <summary>The text of a range's first code with its last unit moved on, as a <c>bfrange</c> maps each code.</summary>
        public static string Offset(string start, int by) =>
            start.Length == 0 ? start : string.Concat(start.AsSpan(0, start.Length - 1), ((char)(start[^1] + by)).ToString());
    }

    [GeneratedRegex(@"/ToUnicode (\d+) 0 R")]
    private static partial Regex ToUnicodeReference();

    [GeneratedRegex(@"startxref\s+(\d+)\s+%%EOF\s*$")]
    private static partial Regex StartXref();

    [GeneratedRegex(@"startxref\s+\d+")]
    private static partial Regex StartXrefValue();

    [GeneratedRegex(@"^xref\s+(\d+) (\d+)\s+((?:\d{10} \d{5} [nf]\s*)+)")]
    private static partial Regex XrefTable();

    [GeneratedRegex(@"(\d{10}) \d{5} ([nf])")]
    private static partial Regex XrefEntry();

    [GeneratedRegex(@"/Length \d+")]
    private static partial Regex LengthEntry();

    [GeneratedRegex(@"(\d+) begin(bfchar|bfrange)\s*(.*?)\s*end\2\s*", RegexOptions.Singleline)]
    private static partial Regex Mappings();

    [GeneratedRegex(@"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]*)>")]
    private static partial Regex CharEntry();

    [GeneratedRegex(@"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>\s*(?:<([0-9A-Fa-f]*)>|\[([^\]]*)\])")]
    private static partial Regex RangeEntry();

    [GeneratedRegex(@"<([0-9A-Fa-f]*)>")]
    private static partial Regex HexString();
}
