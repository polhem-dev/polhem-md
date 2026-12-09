namespace PolhemMd.Associations;

/// <summary>
/// Whether Polhem MD is the app the system opens Markdown files with, and the way to make it so on this platform.
/// </summary>
internal interface IDefaultAppRegistration
{
    /// <summary>Where the user makes the choice when <see cref="MakeDefault"/> leaves it to them.</summary>
    Uri? SystemSettingsPage { get; }

    /// <summary>Whether the system opens a Markdown file from the file manager with Polhem MD now.</summary>
    bool IsDefault();

    /// <summary>
    /// Makes Polhem MD the app that opens Markdown files, or, where the system leaves that choice to the user, offers
    /// the app for it.
    /// </summary>
    DefaultAppResult MakeDefault();

    /// <summary>Points an earlier registration at this copy of the app, in case it moved since.</summary>
    void Refresh();
}
