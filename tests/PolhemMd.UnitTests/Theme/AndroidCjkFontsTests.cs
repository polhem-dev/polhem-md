using Avalonia.Headless.XUnit;
using Avalonia.Media;
using PolhemMd.Theme;

namespace PolhemMd.UnitTests.Theme;

public sealed class AndroidCjkFontsTests
{
    [Theory(DisplayName = "Each Noto Sans CJK name is asked for under the language tag Android lists it under")]
    [InlineData("Noto Sans CJK TC", "zh-Hant")]
    [InlineData("Noto Sans CJK SC", "zh-Hans")]
    [InlineData("Noto Sans CJK JP", "ja")]
    public void LanguageTag(string notoName, string tag)
    {
        Assert.Equal(tag, AndroidCjkFonts.LanguageTag(notoName));
    }

    [AvaloniaFact(DisplayName = "A gathered family gives each weight the face found for it")]
    public void GathersByWeight()
    {
        var regular = Face(FontWeight.Normal);
        var bold = Face(FontWeight.Bold);
        var collection = new AndroidCjkFonts.FaceCollection(new Uri("fonts:TestCjkWeights"), regular.FamilyName);

        Assert.True(collection.TryGather(weight => weight >= FontWeight.SemiBold ? bold : regular));

        Assert.True(collection.TryGetGlyphTypeface(regular.FamilyName, FontStyle.Normal, FontWeight.Bold, FontStretch.Normal, out var gotBold));
        Assert.Same(bold, gotBold);
        Assert.True(collection.TryGetGlyphTypeface(regular.FamilyName, FontStyle.Normal, FontWeight.Normal, FontStretch.Normal, out var gotRegular));
        Assert.Same(regular, gotRegular);
    }

    [AvaloniaFact(DisplayName = "A face of another family is left out of a gathered family")]
    public void LeavesOutOtherFamilies()
    {
        var regular = Face(FontWeight.Normal);
        var collection = new AndroidCjkFonts.FaceCollection(new Uri("fonts:TestCjkOther"), regular.FamilyName + " Other");

        Assert.False(collection.TryGather(_ => regular));
        Assert.False(collection.TryGetGlyphTypeface(regular.FamilyName + " Other", FontStyle.Normal, FontWeight.Normal, FontStretch.Normal, out _));
    }

    [AvaloniaFact(DisplayName = "A Noto Sans CJK family is either missing or draws its own face at each weight, and is gathered once")]
    public void FamilyIsTheNamedFace()
    {
        var family = AndroidCjkFonts.Family("Noto Sans CJK TC");

        Assert.Same(family, AndroidCjkFonts.Family("Noto Sans CJK TC"));
        if (family is not null)
        {
            Assert.True(FontManager.Current.TryGetGlyphTypeface(new Typeface(family, FontStyle.Normal, FontWeight.Bold), out var face));
            Assert.Equal("Noto Sans CJK TC", face.FamilyName);
        }
    }

    private static GlyphTypeface Face(FontWeight weight)
    {
        Assert.True(FontManager.Current.TryGetGlyphTypeface(new Typeface(FontFamily.Default, FontStyle.Normal, weight), out var face));
        return face;
    }
}
