using System.IO.Compression;
using System.Text;
using PolhemMd.Export;

namespace PolhemMd.UnitTests.Export;

public sealed partial class PdfTextLayerTests
{
    private const string Header = "/CIDInit /ProcSet findresource begin\n12 dict begin\nbegincmap\n1 begincodespacerange\n<00> <FF>\nendcodespacerange\n";

    private const string Footer = "endcmap\nCMapName currentdict /CMap defineresource pop\nend\nend\n";

    [Fact(DisplayName = "A character mapped to a Kangxi radical is mapped to the ideograph drawn the same")]
    public void SingleCharacters()
    {
        var cmap = Header + "3 beginbfchar\n<01> <2F00>\n<02> <4E2D>\n<03> <2F3C>\nendbfchar\n" + Footer;

        var repaired = PdfTextLayer.RepairCMap(cmap);

        Assert.NotNull(repaired);
        Assert.Contains("<01> <4E00>", repaired, StringComparison.Ordinal);
        Assert.Contains("<02> <4E2D>", repaired, StringComparison.Ordinal);
        Assert.Contains("<03> <5FC3>", repaired, StringComparison.Ordinal);
        Assert.StartsWith(Header, repaired, StringComparison.Ordinal);
        Assert.EndsWith(Footer, repaired, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "Ranges are written out one character each, with their radicals repaired")]
    public void Ranges()
    {
        var cmap = Header + "1 beginbfchar\n<10> <2F08>\nendbfchar\n2 beginbfrange\n<20> <22> <0041>\n<30> <31> [<2F2F> <0062>]\nendbfrange\n" + Footer;

        var repaired = PdfTextLayer.RepairCMap(cmap);

        Assert.NotNull(repaired);
        foreach (var mapping in new[] { "<10> <4EBA>", "<20> <0041>", "<21> <0042>", "<22> <0043>", "<30> <5DE5>", "<31> <0062>" })
        {
            Assert.Contains(mapping, repaired, StringComparison.Ordinal);
        }
        Assert.DoesNotContain("bfrange", repaired, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "A table with no radical is left as it is")]
    public void NoRadical() =>
        Assert.Null(PdfTextLayer.RepairCMap(Header + "1 beginbfchar\n<01> <4E00>\nendbfchar\n" + Footer));

    [Fact(DisplayName = "The file is rewritten with the repaired table and a cross-reference table that matches it")]
    public void File()
    {
        var table = Header + "1 beginbfchar\n<01> <2F00>\nendbfchar\n" + Footer;
        var pdf = Pdf(
            "<</Type /Catalog>>",
            "<</Type /Font /ToUnicode 3 0 R>>",
            Stream(table),
            Stream("BT /F1 12 Tf (\\001) Tj ET"));

        var repaired = PdfTextLayer.RepairRadicals(pdf);

        Assert.NotSame(pdf, repaired);
        var tables = ToUnicodeTables(repaired);
        Assert.Contains("<01> <4E00>", Assert.Single(tables), StringComparison.Ordinal);
        AssertOffsetsMatch(repaired);
        Assert.Contains("BT /F1 12 Tf", Inflate(Encoding.Latin1.GetString(repaired), 4), StringComparison.Ordinal);
    }

    [Fact(DisplayName = "A file with nothing to repair, or not laid out as expected, comes back as it was")]
    public void Unchanged()
    {
        var clean = Pdf("<</Type /Catalog>>", "<</Type /Font /ToUnicode 3 0 R>>", Stream(Header + "1 beginbfchar\n<01> <4E00>\nendbfchar\n" + Footer));
        var broken = Encoding.Latin1.GetBytes("%PDF-1.4\nnot a real file\n%%EOF\n");

        Assert.Same(clean, PdfTextLayer.RepairRadicals(clean));
        Assert.Same(broken, PdfTextLayer.RepairRadicals(broken));
    }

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

    private static string Stream(string content)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(Encoding.Latin1.GetBytes(content));
        }
        return $"<</Filter /FlateDecode\n/Length {output.Length}>> stream\n{Encoding.Latin1.GetString(output.ToArray())}\nendstream";
    }

    /// <summary>A PDF laid out as Skia writes one: numbered objects, then a classic cross-reference table.</summary>
    private static byte[] Pdf(params string[] objects)
    {
        var text = new StringBuilder("%PDF-1.4\n%Óëéá\n");
        var offsets = new List<int>();
        for (var i = 0; i < objects.Length; i++)
        {
            offsets.Add(text.Length);
            text.Append(System.Globalization.CultureInfo.InvariantCulture, $"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }
        var xref = text.Length;
        text.Append(System.Globalization.CultureInfo.InvariantCulture, $"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets)
        {
            text.Append(System.Globalization.CultureInfo.InvariantCulture, $"{offset:D10} 00000 n \n");
        }
        text.Append(System.Globalization.CultureInfo.InvariantCulture, $"trailer\n<</Size {objects.Length + 1}\n/Root 1 0 R>>\nstartxref\n{xref}\n%%EOF\n");
        return Encoding.Latin1.GetBytes(text.ToString());
    }
}
