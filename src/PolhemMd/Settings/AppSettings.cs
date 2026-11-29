namespace PolhemMd.Settings;

/// <summary>The settings kept between runs. Nothing secret is stored here.</summary>
internal sealed class AppSettings
{
    public ThemePreference Theme { get; set; } = ThemePreference.System;

    public bool AutoSave { get; set; } = true;

    /// <summary>What a new window shows.</summary>
    public ViewMode ViewMode { get; set; } = ViewMode.Split;

    public bool ShowSidebar { get; set; } = true;

    public bool ShowChat { get; set; } = true;

    /// <summary>The folder last opened in the sidebar, which a new window shows again.</summary>
    public string? LastFolder { get; set; }

    /// <summary>The connected models. The app uses the first; choosing among several comes later.</summary>
    public List<ModelSettings> Models { get; set; } = [];
}
