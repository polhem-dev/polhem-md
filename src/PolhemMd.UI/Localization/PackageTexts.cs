using Polhem.Chat;
using Polhem.Markdown;
using Polhem.Markdown.Avalonia;

namespace PolhemMd.Localization;

/// <summary>The texts of the Polhem packages' own controls in the interface language.</summary>
internal static class PackageTexts
{
    /// <summary>The labels of the editor's formatting buttons, or <see langword="null"/> to keep the package's English.</summary>
    public static Func<MarkdownToolbarItem, string>? ToolbarLabels() =>
        Loc.Language == "en" ? null : item => Loc.T("Md_" + item);

    /// <summary>The labels of the find bar, or <see langword="null"/> to keep the package's English.</summary>
    public static Func<MarkdownFindBarItem, string>? FindBarLabels() =>
        Loc.Language == "en" ? null : item => Loc.T("Find_" + item);

    /// <summary>The chat view's texts, as Polhem.Chat ships them for the interface language.</summary>
    public static ChatStrings Chat() => ChatStrings.ForCulture(Loc.Culture);
}
