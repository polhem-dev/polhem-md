namespace PolhemMd.Associations;

/// <summary>What <see cref="IDefaultAppRegistration.MakeDefault"/> achieved.</summary>
internal enum DefaultAppResult
{
    /// <summary>Polhem MD opens Markdown files now.</summary>
    Default,

    /// <summary>
    /// The app is offered for Markdown files, and the user chooses it in the system's settings
    /// (<see cref="IDefaultAppRegistration.SystemSettingsPage"/>): Windows lets no app make itself the default.
    /// </summary>
    ChooseInSystemSettings,

    /// <summary>
    /// The system asks the user to confirm the change in a dialog of its own, and it takes effect once they do: macOS
    /// asks before an app changes which app opens a type of file.
    /// </summary>
    ConfirmInSystemDialog,

    /// <summary>The system did not take the change.</summary>
    Failed,
}
