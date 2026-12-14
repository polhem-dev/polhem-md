using System.Diagnostics.CodeAnalysis;

namespace PolhemMd;

/// <summary>Where the project lives, for the welcome and the About window.</summary>
internal static class ProjectLinks
{
    [SuppressMessage("Minor Code Smell", "S1075:URIs should not be hardcoded", Justification = "The project's own address, shown to people as a link.")]
    public static Uri Repository { get; } = new("https://github.com/polhem-dev/polhem-md");

    /// <summary>Where people report a bug or suggest a change.</summary>
    public static Uri Issues { get; } = new(Repository + "/issues");

    /// <summary>The download site, whose pages are in each language of the interface.</summary>
    [SuppressMessage("Minor Code Smell", "S1075:URIs should not be hardcoded", Justification = "The project's own address, shown to people as a link.")]
    public static Uri Site { get; } = new("https://md.polhem.dev/");

    /// <summary>The download site's home page in <paramref name="language"/> when the site has it, else in English.</summary>
    public static Uri SiteIn(string language) => new(Site, language switch
    {
        "zh-Hant" => "zh-TW/",
        "zh-Hans" => "zh-CN/",
        "ja" => "ja/",
        _ => string.Empty,
    });

    /// <summary>
    /// The privacy policy on the download site, in <paramref name="language"/> (one of <see cref="Localization.Loc.Language"/>'s
    /// values) when the site has it, else in English.
    /// </summary>
    public static Uri PrivacyPolicy(string language) => new(Site, language switch
    {
        "zh-Hant" => "zh-TW/privacy.html",
        "zh-Hans" => "zh-CN/privacy.html",
        "ja" => "ja/privacy.html",
        _ => "privacy.html",
    });
}
