using System.Globalization;
using Avalonia.Media;
using Avalonia.Media.Fonts;
using Avalonia.Threading;
using PolhemMd.Theme;

namespace PolhemMd;

/// <summary>
/// The CJK fonts the page serves under <c>fonts/</c>, downloaded into the app one language at a time: the interface
/// language's before the app starts, and another's when the user switches to it (polhem-dev/polhem-md#246).
/// </summary>
/// <param name="page">The page's address, which <c>fonts/</c> is under.</param>
internal sealed class DownloadedFonts(Uri page)
{
    private readonly HashSet<Uri> _added = [];

    /// <summary>The font file of a language, or <see langword="null"/> when the page could not serve it.</summary>
    public async Task<byte[]?> DownloadAsync(CultureInfo culture)
    {
        using var http = new HttpClient();
        try
        {
            return await http.GetByteArrayAsync(new Uri(page, "fonts/" + AppFonts.BrowserCjkFile(culture)));
        }
        catch (HttpRequestException ex)
        {
            Console.WriteLine($"No CJK font for {culture.Name}: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Adds a downloaded font of a language to the font manager, in the language's own collection. Call on the UI
    /// thread, once Avalonia is set up: a font collection reaches the platform's font manager.
    /// </summary>
    public void Add(CultureInfo culture, byte[] font)
    {
        var key = AppFonts.BrowserCjkCollection(culture);
        if (!_added.Add(key))
        {
            return;
        }
        // The public API reads a font from a file, so the font goes to the runtime's in-memory file system first.
        var path = Path.Combine(Path.GetTempPath(), AppFonts.BrowserCjkFile(culture));
        File.WriteAllBytes(path, font);
        var collection = new Collection(key);
        if (collection.TryAddFontSource(new Uri(path)))
        {
            FontManager.Current.AddFontCollection(collection);
        }
    }

    /// <summary>Downloads and adds the font of a language the user switched to, unless it is there already.</summary>
    public async Task EnsureAsync(CultureInfo culture)
    {
        if (_added.Contains(AppFonts.BrowserCjkCollection(culture)) || await DownloadAsync(culture) is not { } font)
        {
            return;
        }
        await Dispatcher.UIThread.InvokeAsync(() => Add(culture, font));
    }

    private sealed class Collection(Uri key) : FontCollectionBase
    {
        public override Uri Key => key;
    }
}
