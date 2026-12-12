using Avalonia.Media.Fonts;

namespace PolhemMd;

/// <summary>The fonts the page downloaded before the app started.</summary>
internal sealed class DownloadedFonts : FontCollectionBase
{
    public static readonly Uri CollectionKey = new("fonts:downloaded");

    public override Uri Key => CollectionKey;
}
