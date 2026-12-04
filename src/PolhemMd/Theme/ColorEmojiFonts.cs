using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Avalonia.Media;
using Avalonia.Media.Fonts;

namespace PolhemMd.Theme;

/// <summary>
/// The platforms' colour emoji fonts, given in their one weight whatever weight the text asks for, so an emoji in bold
/// text is never made bold by the drawing.
/// </summary>
/// <remarks>
/// WARNING: Skia's PDF output draws a glyph made bold by the drawing from its outline, and a colour emoji has no
/// outline, so an emoji in a heading or in bold text was missing from an exported PDF. Making the picture of an emoji bold
/// changes nothing on screen either. <c>ColorEmojiFontsTests</c> checks that bold text draws its emoji unchanged.
/// </remarks>
internal sealed class ColorEmojiFonts : IFontCollection
{
    /// <summary>The families, by the names macOS, Windows and Linux give them; the ones not installed are skipped.</summary>
    internal static readonly string[] Families = ["Apple Color Emoji", "Segoe UI Emoji", "Noto Color Emoji"];

    private static readonly Uri s_key = new("fonts:emoji");

    /// <summary>
    /// The families as font fallbacks, to come after every other font; the collection is added to the font manager once
    /// the app is set up.
    /// </summary>
    public static IEnumerable<FontFallback> Fallbacks => Families.Select(name => new FontFallback { FontFamily = Family(name) });

    public Uri Key => s_key;

    public int Count => 0;

    public FontFamily this[int index] => throw new ArgumentOutOfRangeException(nameof(index));

    public IEnumerator<FontFamily> GetEnumerator() => Enumerable.Empty<FontFamily>().GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public bool TryGetGlyphTypeface(string familyName, FontStyle style, FontWeight weight, FontStretch stretch, [NotNullWhen(true)] out GlyphTypeface? glyphTypeface)
    {
        glyphTypeface = null;
        // The system's own face, in the weight it has; a slant is still drawn, as the PDF draws it.
        return Families.Contains(familyName, StringComparer.Ordinal)
            && FontManager.Current.TryGetGlyphTypeface(new Typeface(familyName, style), out glyphTypeface);
    }

    public bool TryGetNearestMatch(string familyName, FontStyle style, FontWeight weight, FontStretch stretch, [NotNullWhen(true)] out GlyphTypeface? glyphTypeface) =>
        TryGetGlyphTypeface(familyName, style, weight, stretch, out glyphTypeface);

    public bool TryMatchCharacter(int codepoint, FontStyle fontStyle, FontWeight fontWeight, FontStretch fontStretch, string? familyName, CultureInfo? culture, out Typeface typeface)
    {
        foreach (var name in familyName is null ? Families : [familyName])
        {
            if (TryGetGlyphTypeface(name, fontStyle, fontWeight, fontStretch, out var glyphTypeface) && glyphTypeface.CharacterToGlyphMap.ContainsGlyph(codepoint))
            {
                typeface = new Typeface(Family(name), fontStyle, fontWeight, fontStretch);
                return true;
            }
        }
        typeface = default;
        return false;
    }

    public bool TryGetFamilyTypefaces(string familyName, [NotNullWhen(true)] out IReadOnlyList<Typeface>? familyTypefaces)
    {
        familyTypefaces = null;
        return false;
    }

    public bool TryCreateSyntheticGlyphTypeface(GlyphTypeface glyphTypeface, FontStyle style, FontWeight weight, FontStretch stretch, [NotNullWhen(true)] out GlyphTypeface? syntheticGlyphTypeface)
    {
        syntheticGlyphTypeface = null;
        return false;
    }

    public void Dispose()
    {
    }

    private static FontFamily Family(string name) => new($"{s_key}#{name}");
}
