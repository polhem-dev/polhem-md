using System.Globalization;
using Avalonia.Media;
using Avalonia.Media.Fonts;
using Avalonia.Threading;
using PolhemMd.Theme;

namespace PolhemMd;

/// <summary>
/// The fonts the page serves under <c>fonts/</c>: the CJK fonts, downloaded into the app one language at a time, the
/// interface language's before the app starts and another's when the user switches to it (polhem-dev/polhem-md#246),
/// and the emoji font, downloaded once the app has started (polhem-dev/polhem-md#293).
/// </summary>
/// <param name="page">The page's address, which <c>fonts/</c> is under.</param>
internal sealed class DownloadedFonts(Uri page)
{
    private readonly HashSet<Uri> _added = [];

    /// <summary>The font file of a language, or <see langword="null"/> when the page could not serve it.</summary>
    public Task<byte[]?> DownloadAsync(CultureInfo culture) => DownloadAsync(AppFonts.BrowserCjkFile(culture));

    private async Task<byte[]?> DownloadAsync(string file)
    {
        using var http = new HttpClient();
        try
        {
            return await http.GetByteArrayAsync(new Uri(page, "fonts/" + file));
        }
        catch (HttpRequestException ex)
        {
            Console.WriteLine($"No font {file}: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Adds a downloaded font of a language to the font manager, in the language's own collection. Call on the UI
    /// thread, once Avalonia is set up: a font collection reaches the platform's font manager.
    /// </summary>
    public void Add(CultureInfo culture, byte[] font) => Add(AppFonts.BrowserCjkCollection(culture), AppFonts.BrowserCjkFile(culture), font);

    private void Add(Uri key, string file, byte[] font)
    {
        if (!_added.Add(key))
        {
            return;
        }
        // The public API reads a font from a file, so the font goes to the runtime's in-memory file system first.
        var path = Path.Combine(Path.GetTempPath(), file);
        File.WriteAllBytes(path, font);
        var collection = new Collection(key);
        if (collection.TryAddFontSource(new Uri(path)))
        {
            FontManager.Current.AddFontCollection(collection);
        }
    }

    /// <summary>Downloads and adds the font of a language the user switches to, unless it is there already.</summary>
    public async Task EnsureAsync(CultureInfo culture)
    {
        if (_added.Contains(AppFonts.BrowserCjkCollection(culture)) || await DownloadAsync(culture) is not { } font)
        {
            return;
        }
        await Dispatcher.UIThread.InvokeAsync(() => Add(culture, font));
    }

    /// <summary>
    /// Downloads and adds the emoji font. Until it arrives, and when the page cannot serve it, emoji show as boxes.
    /// </summary>
    public async Task AddEmojiAsync()
    {
        if (await DownloadAsync(AppFonts.BrowserEmojiFile) is { } font)
        {
            await Dispatcher.UIThread.InvokeAsync(() => Add(AppFonts.BrowserEmojiCollection, AppFonts.BrowserEmojiFile, font));
        }
    }

    private sealed class Collection(Uri key) : FontCollectionBase
    {
        public override Uri Key => key;
    }
}
