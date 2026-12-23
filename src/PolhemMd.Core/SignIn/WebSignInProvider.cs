namespace PolhemMd.SignIn;

/// <summary>A service the user signs in to through the sign-in service.</summary>
/// <param name="Id">What the sign-in service's addresses begin with.</param>
/// <param name="Name">The name the user knows it by.</param>
/// <param name="MarkKey">Where the browser's storage keeps the mark that the user is connected.</param>
internal sealed record WebSignInProvider(string Id, string Name, string MarkKey)
{
    public static WebSignInProvider GitHub { get; } = new("github", "GitHub", "polhem-md.github");

    public static WebSignInProvider GoogleDrive { get; } = new("google", "Google Drive", "polhem-md.google-drive");

    /// <summary>
    /// Set in the storage while the service has not been told that the sign-in may no longer outlive the browser session.
    /// </summary>
    public string KeepPendingKey => MarkKey + "-keep-pending";
}
