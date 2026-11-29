using System.Globalization;
using System.Runtime.CompilerServices;
using PolhemMd.Localization;

namespace PolhemMd.UnitTests;

/// <summary>Runs the tests in English, whatever the language of the machine they run on.</summary>
internal static class TestCulture
{
    [ModuleInitializer]
    internal static void UseEnglish() => Loc.SetCulture(CultureInfo.GetCultureInfo("en-US"));
}
