namespace PolhemMd.Updates;

/// <summary>A published version of the app.</summary>
/// <param name="Version">The version its tag names.</param>
/// <param name="Page">The release's page on GitHub, which lists its downloads.</param>
/// <param name="Notes">What changed in it, as Markdown: the version's section of the changelog.</param>
internal sealed record AppRelease(Version Version, Uri Page, string Notes);
