using PolhemMd.Localization;
using SkiaSharp;

namespace PolhemMd.UnitTests.Theme;

public sealed class LanguageNameFontsTests
{
    [Fact(DisplayName = "The web app's language name fonts draw every language's own name; tools/fonts/make-language-name-fonts.sh remakes them")]
    public void CoverEveryName()
    {
        var folder = Path.Combine(RepositoryRoot(), "src", "PolhemMd.Browser", "Assets", "LanguageNames");
        foreach (var (culture, name) in Loc.Languages.Where(l => l.Name.Any(c => c > 0x2E80)))
        {
            var code = culture switch
            {
                "zh-CN" => "SC",
                "ja-JP" => "JP",
                _ => "TC",
            };
            using var typeface = SKTypeface.FromFile(Path.Combine(folder, $"NotoSans{code}-LanguageName.otf"));
            Assert.NotNull(typeface);
            Assert.Equal($"Noto Sans {code}", typeface.FamilyName);
            Assert.True(typeface.ContainsGlyphs(name), $"The {code} font lacks a character of {name}.");
        }
        Assert.True(File.Exists(Path.Combine(folder, "LICENSE.txt")));
    }

    private static string RepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "PolhemMd.slnx")))
            {
                return folder.FullName;
            }
        }
        throw new DirectoryNotFoundException("The repository root was not found.");
    }
}
