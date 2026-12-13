using System.Globalization;
using Avalonia.Media;
using Avalonia.Media.Fonts;

namespace PolhemMd.Theme;

/// <summary>
/// Android's Noto Sans CJK, one language's faces of it gathered under a family name in a font collection of the app's
/// own, so CJK text can be drawn in a family that has its glyphs and each of its weights.
/// </summary>
/// <remarks>
/// Android lists Noto Sans CJK in <c>fonts.xml</c> under languages, not under a family name, so Avalonia cannot find it
/// by name and draws CJK text in a fallback font. Within a line Avalonia reuses that fallback with the weight of the
/// earlier text (AvaloniaUI/Avalonia#18199), so a bold word after plain CJK text shows plain. Android's font manager
/// does find the language's face by its language tag, at each weight of the font's <c>wght</c> axis, so each weight is
/// asked for once and kept under the family name, where a run that names the family finds its own weight.
/// </remarks>
internal static class AndroidCjkFonts
{
    // A Han character, which every language's face of Noto Sans CJK has.
    private const int Han = '中';

    private static readonly Lock s_lock = new();

    private static readonly Dictionary<string, string?> s_families = [];

    /// <summary>
    /// Gets the family name of the named Noto Sans CJK language, gathering it the first time, or <see langword="null"/>
    /// when Android does not answer with that face.
    /// </summary>
    /// <param name="notoName">One of <c>Noto Sans CJK TC</c>, <c>Noto Sans CJK SC</c> or <c>Noto Sans CJK JP</c>.</param>
    public static string? Family(string notoName)
    {
        lock (s_lock)
        {
            if (!s_families.TryGetValue(notoName, out var family))
            {
                family = Load(notoName);
                s_families[notoName] = family;
            }
            return family;
        }
    }

    /// <summary>The language tag Android's <c>fonts.xml</c> lists the named face under.</summary>
    internal static string LanguageTag(string notoName) => notoName switch
    {
        "Noto Sans CJK SC" => "zh-Hans",
        "Noto Sans CJK JP" => "ja",
        _ => "zh-Hant",
    };

    private static string? Load(string notoName)
    {
        var culture = new CultureInfo(LanguageTag(notoName));
        var collection = new FaceCollection(new Uri("fonts:PolhemCjk" + notoName[^2..]), notoName);
        if (!collection.TryGather(weight => MatchedFace(culture, weight)))
        {
            return null;
        }
        FontManager.Current.AddFontCollection(collection);
        return collection.Key + "#" + notoName;
    }

    /// <summary>The face the platform draws a Han character in for the language and weight.</summary>
    private static GlyphTypeface? MatchedFace(CultureInfo culture, FontWeight weight)
    {
        // NOTE: Avalonia answers a request from its cache when a face cached there has exactly the requested style,
        // weight and width, whatever its language, so the plain weights already drawn come back as the face of another
        // language. A width no text uses is never cached, so Android is asked each time, and Android ignores it for
        // these fonts, which have one width.
        var fonts = FontManager.Current;
        return fonts.TryMatchCharacter(Han, FontStyle.Normal, weight, FontStretch.UltraCondensed, null, culture, out var typeface)
            && fonts.TryGetGlyphTypeface(typeface, out var face)
            ? face
            : null;
    }

    /// <summary>A family of faces gathered by weight.</summary>
    internal sealed class FaceCollection(Uri key, string familyName) : FontCollectionBase
    {
        public override Uri Key => key;

        /// <summary>
        /// Keeps the face <paramref name="faceAt"/> gives for each weight from 100 to 900 under that weight, when it is
        /// of the family; a face of another family is left out rather than drawn in place of this one.
        /// </summary>
        /// <returns>Whether any face was kept.</returns>
        public bool TryGather(Func<FontWeight, GlyphTypeface?> faceAt)
        {
            var gathered = false;
            for (var weight = 100; weight <= 900; weight += 100)
            {
                if (faceAt((FontWeight)weight) is { } face && string.Equals(face.FamilyName, familyName, StringComparison.Ordinal))
                {
                    gathered |= TryAddGlyphTypeface(familyName, new FontCollectionKey(FontStyle.Normal, (FontWeight)weight, FontStretch.Normal), face);
                }
            }
            return gathered;
        }
    }
}
