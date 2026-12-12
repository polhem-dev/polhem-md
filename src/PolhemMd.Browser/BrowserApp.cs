using System.Runtime.InteropServices.JavaScript;

namespace PolhemMd;

/// <summary>The app in the browser, which names the document shown in the browser's tab.</summary>
internal sealed partial class BrowserApp : SingleViewApp
{
    /// <inheritdoc/>
    protected override void ShowTitle(string title) => SetTitle($"{title} - Polhem MD");

    /// <inheritdoc/>
    protected override bool GitHubByToken => true;

    [JSImport("setTitle", "main.js")]
    private static partial void SetTitle(string title);
}
