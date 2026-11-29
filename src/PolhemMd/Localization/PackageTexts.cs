using System.Globalization;
using System.Resources;
using Polhem.Chat;
using Polhem.Markdown;
using Polhem.Markdown.Avalonia;

namespace PolhemMd.Localization;

/// <summary>The texts of the Polhem packages' own controls in the interface language.</summary>
internal static class PackageTexts
{
    private static readonly ResourceManager s_chatTexts = new("PolhemMd.Localization.ChatTexts", typeof(PackageTexts).Assembly);

    /// <summary>The labels of the editor's formatting buttons, or <see langword="null"/> to keep the package's English.</summary>
    public static Func<MarkdownToolbarItem, string>? ToolbarLabels() =>
        Loc.Language == "en" ? null : item => Loc.T("Md_" + item);

    /// <summary>The labels of the find bar, or <see langword="null"/> to keep the package's English.</summary>
    public static Func<MarkdownFindBarItem, string>? FindBarLabels() =>
        Loc.Language == "en" ? null : item => Loc.T("Find_" + item);

    /// <summary>
    /// The chat view's texts. Polhem.Chat ships English and Traditional Chinese; the app's own resources give Simplified
    /// Chinese and Japanese, over the English ones.
    /// </summary>
    public static ChatStrings Chat()
    {
        var culture = Loc.Culture;
        var strings = ChatStrings.ForCulture(culture);
        if (Loc.Language is "zh-Hans" or "ja"
            && s_chatTexts.GetResourceSet(CultureInfo.GetCultureInfo(Loc.Language), createIfNotExists: true, tryParents: false) is { } texts)
        {
            foreach (System.Collections.DictionaryEntry entry in texts)
            {
                if (entry.Key is string name && entry.Value is string value
                    && typeof(ChatStrings).GetProperty(name) is { CanWrite: true } property && property.PropertyType == typeof(string))
                {
                    property.SetValue(strings, value);
                }
            }
        }
        strings.Culture = culture;
        return strings;
    }
}
