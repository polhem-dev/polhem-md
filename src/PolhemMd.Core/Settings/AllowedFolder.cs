namespace PolhemMd.Settings;

/// <summary>A folder the user let the sandboxed app read, kept with its bookmark so it is not asked for again.</summary>
internal sealed class AllowedFolder
{
    public string Path { get; set; } = string.Empty;

    public string Bookmark { get; set; } = string.Empty;
}
