namespace PolhemMd.UnitTests.Localization;

/// <summary>
/// The tests that change the interface language, which is global to the app: they run on their own, after the others,
/// so a test running beside them never reads its texts in another language.
/// </summary>
[CollectionDefinition(nameof(InterfaceLanguageTests), DisableParallelization = true)]
public sealed class InterfaceLanguageTests;
