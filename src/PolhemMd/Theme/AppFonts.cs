using System.Globalization;
using Avalonia.Media;
using Avalonia.Media.Fonts;
using PolhemMd.Settings;

namespace PolhemMd.Theme;

/// <summary>
/// The fonts the app draws in: Geist and Geist Mono, shipped with the app, for the interface, the document and code;
/// the platforms' CJK fonts for Chinese and Japanese; and the kind of font the user chose for the document.
/// </summary>
/// <remarks>
/// Geist is the open (SIL OFL) family that Claude Desktop's own interface font is drawn from. Each family is a list of
/// names; Avalonia uses the first one it has, so one value covers macOS, Windows and Linux. macOS's own interface font
/// (San Francisco) is not among them: Skia cannot find it by name, and it may not be shipped.
/// </remarks>
internal static class AppFonts
{
    public const string Interface = "fonts:Geist#Geist";

    private const string Serif = "Georgia, Cambria, Times New Roman, Noto Serif, DejaVu Serif";

    private const string Mono = "fonts:Geist#Geist Mono, Menlo, Cascadia Mono, Consolas, DejaVu Sans Mono";

    /// <summary>
    /// The CJK families, the language's own first: Simplified Chinese, Japanese, or else Traditional Chinese. A
    /// Chinese character shared by the languages is drawn in the form that language's readers expect.
    /// </summary>
    public static IReadOnlyList<string> CjkFamilies(CultureInfo culture)
    {
        string[] traditional = ["PingFang TC", "Microsoft JhengHei UI", "Microsoft JhengHei", "Noto Sans CJK TC"];
        string[] simplified = ["PingFang SC", "Microsoft YaHei UI", "Microsoft YaHei", "Noto Sans CJK SC"];
        string[] japanese = ["Hiragino Sans", "Yu Gothic UI", "Yu Gothic", "Noto Sans CJK JP"];
        var name = culture.Name;
        var first = name.StartsWith("ja", StringComparison.OrdinalIgnoreCase) ? japanese
            : name.StartsWith("zh-Hans", StringComparison.OrdinalIgnoreCase) || name.Equals("zh-CN", StringComparison.OrdinalIgnoreCase)
                || name.Equals("zh-SG", StringComparison.OrdinalIgnoreCase) ? simplified
            : traditional;
        return [.. first, .. new[] { traditional, simplified, japanese }.Where(f => f != first).SelectMany(f => f)];
    }

    /// <summary>The CJK families as one family list, for the viewer and the chat.</summary>
    public static FontFamily Cjk(CultureInfo culture) => new(string.Join(", ", CjkFamilies(culture)));

    /// <summary>The document's font: the chosen kind, then the CJK families for the characters it lacks.</summary>
    public static FontFamily Document(EditorFont font, CultureInfo culture)
    {
        var main = font switch
        {
            EditorFont.Serif => Serif,
            EditorFont.Mono => Mono,
            _ => Interface,
        };
        return new FontFamily($"{main}, {string.Join(", ", CjkFamilies(culture))}");
    }

    /// <summary>The fonts shipped in the app's resources, under the name <c>fonts:Geist</c>.</summary>
    public static EmbeddedFontCollection Collection() =>
        new(new Uri("fonts:Geist", UriKind.Absolute), new Uri("avares://PolhemMd/Assets/Fonts", UriKind.Absolute));

    /// <summary>The font of code: inline code and code blocks in the preview, and the AI's text in the editor's cards.</summary>
    public static FontFamily Code { get; } = new(Mono);
}
