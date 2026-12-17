using System.Globalization;
using Avalonia.Media;
using PolhemMd.Settings;

namespace PolhemMd.Theme;

/// <summary>
/// The fonts the app draws in: Inter for the interface, as Polhem's DefineEditor does, the platforms' CJK fonts for
/// Chinese and Japanese, and the font the user chose for the document.
/// </summary>
/// <remarks>
/// Each family is a list of names; Avalonia uses the first one installed, so one value covers macOS, Windows and Linux.
/// macOS's own interface font (San Francisco) is not among them: Skia cannot find it by name, and it may not be shipped.
/// </remarks>
internal static class AppFonts
{
    public const string Interface = "fonts:Inter#Inter";

    internal const string Serif = "Georgia, Cambria, Times New Roman, Noto Serif, DejaVu Serif";

    internal const string Mono = "Menlo, Cascadia Mono, Consolas, DejaVu Sans Mono, Liberation Mono";

    /// <summary>
    /// The CJK families, the language's own first: Simplified Chinese, Japanese, or else Traditional Chinese. A
    /// Chinese character shared by the languages is drawn in the form that language's readers expect.
    /// </summary>
    public static IReadOnlyList<string> CjkFamilies(CultureInfo culture) =>
        OperatingSystem.IsBrowser() ? BrowserCjkFamilies(culture) : CjkFamilies(culture, OperatingSystem.IsAndroid());

    /// <summary>
    /// The browser's CJK families, the language's own first: Noto Sans SC, JP and TC, each in a font collection of its own,
    /// <see cref="BrowserCjkCollection(CultureInfo)"/>. A canvas cannot reach the system's fonts, and the page downloads only the
    /// interface language's font (polhem-dev/polhem-md#246), so the families not downloaded yet are skipped.
    /// </summary>
    internal static IReadOnlyList<string> BrowserCjkFamilies(CultureInfo culture)
    {
        string[] codes = ["TC", "SC", "JP"];
        var first = BrowserCjkCode(culture);
        return [.. codes.OrderBy(code => code == first ? 0 : 1).Select(code => $"{CollectionKey(code)}#Noto Sans {code}")];
    }

    /// <summary>
    /// The key of the font collection the browser adds a language's CJK font to. Each language has its own, because a
    /// collection remembers a family it did not have, while a collection added later is found.
    /// </summary>
    public static Uri BrowserCjkCollection(CultureInfo culture) => new(CollectionKey(BrowserCjkCode(culture)));

    private static string CollectionKey(string code) => "fonts:cjk-" + code.ToLowerInvariant();

    /// <summary>The file the browser downloads for the language's CJK font, as the page serves it under <c>fonts/</c>.</summary>
    public static string BrowserCjkFile(CultureInfo culture) => $"NotoSans{BrowserCjkCode(culture)}-Regular.otf";

    // The region code of the Noto Sans CJK subset for the language: SC, JP, or else TC, as CjkFamilies orders them.
    private static string BrowserCjkCode(CultureInfo culture) => CjkFamilies(culture, android: true)[0][^2..];

    /// <summary>
    /// The browser's emoji family, Noto Color Emoji, in a font collection of its own, <see cref="BrowserEmojiCollection"/>.
    /// It comes last among the fallbacks, after the CJK families, because it also has digits and a few symbols.
    /// </summary>
    internal const string BrowserEmojiFamily = "fonts:emoji#Noto Color Emoji";

    /// <summary>The key of the font collection the browser adds the emoji font to.</summary>
    public static Uri BrowserEmojiCollection { get; } = new("fonts:emoji");

    /// <summary>The file the browser downloads for the emoji font, as the page serves it under <c>fonts/</c>.</summary>
    public const string BrowserEmojiFile = "Noto-COLRv1.ttf";

    /// <summary>
    /// The browser's font fallbacks: the CJK families, the language's own first, then the emoji family
    /// (polhem-dev/polhem-md#293).
    /// </summary>
    public static IReadOnlyList<string> BrowserFallbacks(CultureInfo culture) => [.. BrowserCjkFamilies(culture), BrowserEmojiFamily];

    /// <summary>The CJK families, for Android or for the other platforms.</summary>
    /// <remarks>
    /// On Android a family list that names two of Noto Sans CJK's languages, such as TC and SC, made Avalonia 12.2.1 draw
    /// every CJK character in the app as empty boxes or wrong glyphs, not only in that list (polhem-dev/polhem-md#252);
    /// with 12.2.2 the same list drew correctly in the emulator. Android's Noto Sans CJK is one font collection for all of
    /// them, and Android finds the language's face by the text's culture rather than by name, so the list there is the
    /// language's own name alone.
    /// </remarks>
    internal static IReadOnlyList<string> CjkFamilies(CultureInfo culture, bool android)
    {
        string[] traditional = ["PingFang TC", "Microsoft JhengHei UI", "Microsoft JhengHei", "Noto Sans CJK TC"];
        string[] simplified = ["PingFang SC", "Microsoft YaHei UI", "Microsoft YaHei", "Noto Sans CJK SC"];
        string[] japanese = ["Hiragino Sans", "Yu Gothic UI", "Yu Gothic", "Noto Sans CJK JP"];
        var name = culture.Name;
        var isSimplified = name.StartsWith("zh-Hans", StringComparison.OrdinalIgnoreCase)
            || name.Equals("zh-CN", StringComparison.OrdinalIgnoreCase) || name.Equals("zh-SG", StringComparison.OrdinalIgnoreCase);
        var first = traditional;
        if (name.StartsWith("ja", StringComparison.OrdinalIgnoreCase))
        {
            first = japanese;
        }
        else if (isSimplified)
        {
            first = simplified;
        }
        if (android)
        {
            return [first[^1]];
        }
        return [.. first, .. new[] { traditional, simplified, japanese }.Where(f => f != first).SelectMany(f => f)];
    }

    /// <summary>The CJK families as one family list, for the viewer and the chat.</summary>
    public static FontFamily Cjk(CultureInfo culture) => new(CjkList(culture));

    /// <summary>The document's font: the chosen kind, then the CJK families for the characters it lacks.</summary>
    public static FontFamily Document(EditorFont font, CultureInfo culture)
    {
        var main = font switch
        {
            EditorFont.Serif => Serif,
            EditorFont.Mono => Mono,
            _ => Interface,
        };
        return new FontFamily($"{main}, {CjkList(culture)}");
    }

    /// <summary>
    /// The CJK families as a list, which on Android is the language's face of Noto Sans CJK loaded by
    /// <see cref="AndroidCjkFonts"/> when the device has it.
    /// </summary>
    private static string CjkList(CultureInfo culture)
    {
        var families = CjkFamilies(culture);
        if (OperatingSystem.IsAndroid() && AndroidCjkFonts.Family(families[0]) is { } loaded)
        {
            return loaded;
        }
        return string.Join(", ", families);
    }

    /// <summary>The font of code: inline code and code blocks in the preview, and the AI's text in the editor's cards.</summary>
    public static FontFamily Code { get; } = new(Mono);
}
