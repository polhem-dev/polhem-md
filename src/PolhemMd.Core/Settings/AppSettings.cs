using System.Text.Json.Serialization;

namespace PolhemMd.Settings;

/// <summary>The settings kept between runs. Nothing secret is stored here.</summary>
internal sealed class AppSettings : IJsonOnDeserialized
{
    public ThemePreference Theme { get; set; } = ThemePreference.System;

    public bool AutoSave { get; set; } = true;

    /// <summary>Whether text the AI wrote is drawn in violet until the user changes it.</summary>
    public bool MarkAiText { get; set; } = true;

    /// <summary>Whether a new window opens to read or to edit.</summary>
    public DocumentMode Mode { get; set; } = DocumentMode.Read;

    /// <summary>Whether a new tab shows the preview beside the editor: the choice the user made last.</summary>
    public bool SplitPreview { get; set; } = true;

    /// <summary>The view mode of settings saved before <see cref="Mode"/>; read once into it, and never written.</summary>
    [JsonPropertyName("viewMode")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ViewMode? LegacyViewMode { get; set; }

    public bool ShowSidebar { get; set; } = true;

    /// <summary>The kind of font the document is drawn in, in the editor and the preview.</summary>
    public EditorFont EditorFont { get; set; } = EditorFont.Sans;

    /// <summary>The size of the document's text, in points.</summary>
    public double EditorFontSize { get; set; } = 15;

    /// <summary>How wide the preview's text grows, counted in the document's font size.</summary>
    public ReadingWidth ReadingWidth { get; set; } = ReadingWidth.Standard;

    /// <summary>Whether a new window shows the AI chat; off by default, so the first window has room for the document.</summary>
    public bool ShowChat { get; set; }

    /// <summary>The interface language as a culture name, such as zh-TW, or <see langword="null"/> to follow the system.</summary>
    public string? Language { get; set; }

    /// <summary>Whether the editor shows its formatting buttons above the text; on by default, so they are found.</summary>
    public bool ShowFormattingBar { get; set; } = true;

    /// <summary>Whether the preview's table of contents is pinned beside the text, while only the preview shows.</summary>
    public bool PinOutline { get; set; }

    /// <summary>Whether a document from the web loads its images from other sites at once, without asking first.</summary>
    public bool LoadRemoteImages { get; set; }

    /// <summary>
    /// The host names of the sites whose images a document from the web loads at once, as
    /// <see cref="Documents.ImageSites"/> matches them.
    /// </summary>
    public List<string> TrustedImageSites { get; set; } = [];

    /// <summary>
    /// Whether Read, the preview and the exports show a document's front matter: its title, date, author, tags and other
    /// fields. Off by default, as the sites that publish Markdown do not show it in the text either.
    /// </summary>
    public bool ShowFrontMatter { get; set; }

    /// <summary>
    /// Whether the web app has said, at the first save by download, where the file goes; it says so once
    /// (polhem-dev/polhem-md#312).
    /// </summary>
    public bool ExplainedDownloadSave { get; set; }

    /// <summary>Whether the app asks GitHub once a day for a newer version and says when there is one.</summary>
    public bool CheckForUpdates { get; set; } = true;

    /// <summary>When the app last learned the latest version, so it asks again only a day later.</summary>
    public DateTimeOffset? LastUpdateCheck { get; set; }

    /// <summary>The version the user chose to skip, such as <c>0.4.0</c>, which the daily check does not offer again.</summary>
    public string? SkippedVersion { get; set; }

    /// <summary>
    /// The folder last opened, as versions before workspaces kept it. It is read once into
    /// <see cref="RecentWorkspaces"/> and not written again (polhem-dev/polhem-md#138).
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LastFolder { get; set; }

    /// <summary>The bookmark of <see cref="LastFolder"/> on macOS, read once as <see cref="LastFolder"/> is.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LastFolderBookmark { get; set; }

    /// <summary>The folders the user let the sandboxed app read beside the files they opened, the latest first.</summary>
    public List<AllowedFolder> AllowedFolders { get; set; } = [];

    /// <summary>
    /// The full name of the GitHub repository last listed, such as <c>octo/notes</c>, as versions before workspaces kept
    /// it; read once as <see cref="LastFolder"/> is.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LastGitHubRepository { get; set; }

    /// <summary>The branch of <see cref="LastGitHubRepository"/> last listed, read once as <see cref="LastFolder"/> is.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LastGitHubBranch { get; set; }

    /// <summary>The connected models, in the order the settings list them.</summary>
    public List<ModelSettings> Models { get; set; } = [];

    /// <summary>The model a new chat and a command without its own model use; the first usable one when unset.</summary>
    public string? DefaultModelId { get; set; }

    /// <summary>The user's own commands, offered after the built-in ones.</summary>
    public List<CustomCommand> Commands { get; set; } = [];

    /// <summary>The windows open when the app last quit, with their tabs, which the next run opens again.</summary>
    public List<SavedWindow> OpenWindows { get; set; } = [];

    /// <summary>
    /// Whether the user was told, the first time they used AI on a Google Drive document, that its content goes to the
    /// model they set up.
    /// </summary>
    public bool DriveAiNoticeShown { get; set; }

    /// <summary>The documents opened lately, the latest first, which File > Open Recent lists.</summary>
    public List<RecentDocument> RecentDocuments { get; set; } = [];

    /// <summary>The workspaces opened lately, the latest first, which the welcome page and File > Open Recent list.</summary>
    public List<SavedWorkspace> RecentWorkspaces { get; set; } = [];

    /// <summary>The model the default applies to: <see cref="DefaultModelId"/> when usable, or else the first usable one.</summary>
    [JsonIgnore]
    public ModelSettings? DefaultModel =>
        Models.FirstOrDefault(m => m.Id == DefaultModelId && m.IsComplete) ?? Models.FirstOrDefault(m => m.IsComplete);

    /// <summary>The usable model with the ID, or the default model when there is none.</summary>
    public ModelSettings? ModelOrDefault(string? id) =>
        Models.FirstOrDefault(m => m.Id == id && m.IsComplete) ?? DefaultModel;

    /// <summary>Reads the view mode of older settings into the mode and the preview choice.</summary>
    public void OnDeserialized()
    {
        if (LegacyViewMode is not { } legacy)
        {
            return;
        }
        Mode = legacy == ViewMode.PreviewOnly ? DocumentMode.Read : DocumentMode.Edit;
        SplitPreview = legacy != ViewMode.EditorOnly;
        LegacyViewMode = null;
    }
}
