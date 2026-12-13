using System.Runtime.InteropServices.JavaScript;
using PolhemMd.Credentials;

namespace PolhemMd;

/// <summary>
/// The app in the browser, which names the document shown in the browser's tab, says whether the browser writes a
/// picked file back in place, keeps the keys in the site's storage while the user lets it, connects GitHub with a
/// pasted token, and does not let the assistant read web pages.
/// </summary>
internal sealed partial class BrowserApp : SingleViewApp
{
    /// <inheritdoc/>
    protected override void ShowTitle(string title) => SetTitle($"{title} - Polhem MD");

    /// <inheritdoc/>
    protected override bool GitHubByToken => true;

    /// <inheritdoc/>
    protected override bool PickedFilesWritable => CanSaveInPlace();

    /// <inheritdoc/>
    protected override bool ReadsWebPages => false;

    [JSImport("canSaveInPlace", "main.js")]
    private static partial bool CanSaveInPlace();

    /// <inheritdoc/>
    protected override ICredentialStore CreateCredentialStore() => new SiteCredentialStore(BrowserData.Instance);

    [JSImport("setTitle", "main.js")]
    private static partial void SetTitle(string title);
}
