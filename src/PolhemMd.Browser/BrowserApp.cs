using System.Runtime.InteropServices.JavaScript;

namespace PolhemMd;

/// <summary>
/// The app in the browser, which names the document shown in the browser's tab and says whether the browser writes a
/// picked file back in place.
/// </summary>
internal sealed partial class BrowserApp : SingleViewApp
{
    /// <inheritdoc/>
    protected override void ShowTitle(string title) => SetTitle($"{title} - Polhem MD");

    /// <inheritdoc/>
    protected override bool PickedFilesWritable => CanSaveInPlace();

    [JSImport("canSaveInPlace", "main.js")]
    private static partial bool CanSaveInPlace();

    [JSImport("setTitle", "main.js")]
    private static partial void SetTitle(string title);
}
