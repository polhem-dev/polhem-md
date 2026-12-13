using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Polhem.Chat;
using Polhem.Markdown;
using Polhem.Markdown.Avalonia;
using PolhemMd.AI;
using PolhemMd.Localization;
using PolhemMd.Views;
using PolhemMd.Settings;
using PolhemMd.Credentials;

namespace PolhemMd.UnitTests.Localization;

[Collection(nameof(InterfaceLanguageTests))]
public sealed partial class LocTests
{
    public static TheoryData<string> Translations => ["zh-Hant", "zh-Hans", "ja"];

    [Theory(DisplayName = "Every text of the interface is translated, with the same values put in as the English")]
    [MemberData(nameof(Translations))]
    public void EveryKeyTranslated(string language)
    {
        var english = Entries(Strings.ResourceManager, CultureInfo.InvariantCulture);
        var translated = Entries(Strings.ResourceManager, CultureInfo.GetCultureInfo(language));

        Assert.NotEmpty(english);
        Assert.All(english, entry =>
        {
            Assert.True(translated.TryGetValue(entry.Key, out var text), $"{language} has no {entry.Key}");
            Assert.False(string.IsNullOrWhiteSpace(text), $"{language} {entry.Key} is empty");
            Assert.Equal(Placeholders(entry.Value), Placeholders(text));
        });
        Assert.Empty(translated.Keys.Except(english.Keys));
    }

    [Theory(DisplayName = "Chinese text keeps a space, or a quotation mark, between Chinese characters and Latin letters or values")]
    [InlineData("zh-Hant")]
    [InlineData("zh-Hans")]
    public void ChineseSpacing(string language)
    {
        var translated = Entries(Strings.ResourceManager, CultureInfo.GetCultureInfo(language));

        Assert.All(translated, entry => Assert.DoesNotMatch(CjkNextToLatin(), entry.Value));
    }

    [Fact(DisplayName = "Every formatting button and part of the find bar has a label")]
    public void PackageLabelsComplete()
    {
        var keys = Entries(Strings.ResourceManager, CultureInfo.InvariantCulture).Keys.ToHashSet(StringComparer.Ordinal);

        Assert.All(Enum.GetNames<MarkdownToolbarItem>(), item => Assert.Contains("Md_" + item, keys));
        Assert.All(Enum.GetNames<MarkdownFindBarItem>(), item => Assert.Contains("Find_" + item, keys));
    }

    [Theory(DisplayName = "The language follows the system when the app is translated into it, and is English otherwise")]
    [InlineData(null, "zh-TW", "zh-TW")]
    [InlineData(null, "zh-HK", "zh-HK")]
    [InlineData(null, "ja-JP", "ja-JP")]
    [InlineData(null, "fr-FR", "en-US")]
    [InlineData("zh-CN", "fr-FR", "zh-CN")]
    [InlineData("xx-XX", "en-GB", "en-GB")]
    public void Resolves(string? chosen, string system, string expected)
    {
        Assert.Equal(expected, Loc.ResolveAgainst(chosen, CultureInfo.GetCultureInfo(system)).Name);
    }

    [AvaloniaFact(DisplayName = "Following the system after choosing another language gives the system's language, not the one shown")]
    public void FollowsSystemAfterAnotherLanguage()
    {
        var before = Loc.Culture;
        var other = Loc.Resolve(null).Name == "ja-JP" ? "zh-TW" : "ja-JP";
        try
        {
            Loc.SetCulture(CultureInfo.GetCultureInfo(other));

            Assert.Equal(Loc.ResolveAgainst(null, Loc.SystemCulture).Name, Loc.Resolve(null).Name);
            Assert.NotEqual(other, Loc.Resolve(null).Name);
        }
        finally
        {
            Loc.SetCulture(before);
        }
    }

    [AvaloniaFact(DisplayName = "The items Avalonia adds to the macOS application menu are named in the interface language, and others are left alone")]
    public void NamesStandardAppMenuItems()
    {
        using var temp = new TempDirectory();
        var appSession = new AppSession(
            new SettingsStore(Path.Combine(temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        var menu = AppMenu.CreateApplicationMenu(appSession);
        var own = menu.Items.Count;
        string[] added = ["Services", "Hide Polhem MD", "Hide Others", "Show All", "Quit", "Something Else"];
        foreach (var header in added)
        {
            menu.Add(new NativeMenuItem(header));
        }
        var headers = () => menu.Items.Skip(own).OfType<NativeMenuItem>().Select(i => i.Header).ToArray();
        try
        {
            Assert.Equal(["Services", "Hide Polhem MD", "Hide Others", "Show All", "Quit Polhem MD", "Something Else"], headers());
            Loc.SetCulture(CultureInfo.GetCultureInfo("zh-TW"));

            Assert.Equal(["服務", "隱藏 Polhem MD", "隱藏其他", "顯示全部", "結束 Polhem MD", "Something Else"], headers());
        }
        finally
        {
            Loc.SetCulture(CultureInfo.GetCultureInfo("en-US"));
        }
    }

    [AvaloniaFact(DisplayName = "Bound texts, menus and formatted texts change at once with the language")]
    public void SwitchesAtOnce()
    {
        var text = LocBindings.Bind(new TextBlock(), TextBlock.TextProperty, nameof(Strings.Action_Save));
        var item = LocBindings.Bind(new NativeMenuItem(), NativeMenuItem.HeaderProperty, nameof(Strings.Menu_File));
        var followed = 0;
        Loc.Follow(this, () => followed++);
        try
        {
            Assert.Equal("Save", text.Text);
            Loc.SetCulture(CultureInfo.GetCultureInfo("zh-TW"));

            Assert.Equal("儲存", text.Text);
            Assert.Equal("檔案", item.Header);
            Assert.Equal(2, followed);
            Assert.Equal("1,234 個字詞　5 個字元", Loc.F(nameof(Strings.Status_Counts), 1234, 5));
            Assert.Equal("潤飾", CommandLibrary.BuiltIn[0].Name);
            Assert.Equal("/polish", "/" + CommandLibrary.BuiltIn[0].SlashName);
            Assert.Equal("縮短", CommandLibrary.Match(CommandLibrary.BuiltIn, "sho")[0].Name);
        }
        finally
        {
            Loc.SetCulture(CultureInfo.GetCultureInfo("en-US"));
        }
        Assert.Equal("Save", text.Text);
    }

    [AvaloniaFact(DisplayName = "The chat view's texts and the editor's labels follow the interface language")]
    public void ChatStringsFollow()
    {
        try
        {
            Loc.SetCulture(CultureInfo.GetCultureInfo("zh-TW"));
            Assert.Equal("送出", PackageTexts.Chat().Send);
            Loc.SetCulture(CultureInfo.GetCultureInfo("ja-JP"));
            Assert.Equal("送信", PackageTexts.Chat().Send);
            Assert.Equal("太字", PackageTexts.ToolbarLabels()!(MarkdownToolbarItem.Bold));
        }
        finally
        {
            Loc.SetCulture(CultureInfo.GetCultureInfo("en-US"));
        }
        Assert.Null(PackageTexts.ToolbarLabels());
    }

    private static Dictionary<string, string> Entries(ResourceManager resources, CultureInfo culture) =>
        resources.GetResourceSet(culture, createIfNotExists: true, tryParents: false)!
            .Cast<DictionaryEntry>()
            .ToDictionary(e => (string)e.Key, e => (string)e.Value!, StringComparer.Ordinal);

    private static List<string> Placeholders(string text) =>
        [.. PlaceholderPattern().Matches(text).Select(m => m.Groups[1].Value).Order(StringComparer.Ordinal)];

    [GeneratedRegex(@"[\u3400-\u9fff][A-Za-z0-9{]|[A-Za-z0-9}][\u3400-\u9fff]")]
    private static partial Regex CjkNextToLatin();

    [GeneratedRegex(@"\{(\d+)")]
    private static partial Regex PlaceholderPattern();
}
