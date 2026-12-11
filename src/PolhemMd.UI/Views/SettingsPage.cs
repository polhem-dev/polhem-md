namespace PolhemMd.Views;

/// <summary>The pages of the settings window, in the order they show.</summary>
internal enum SettingsPage
{
    /// <summary>Language, theme, the document's font and other preferences, which apply at once.</summary>
    General,

    /// <summary>The AI models and their keys.</summary>
    Models,

    /// <summary>The custom AI commands.</summary>
    Commands,

    /// <summary>The services Polhem MD connects to, such as GitHub and Google Drive.</summary>
    Connections,
}
