using System.Text.Json;
using PolhemMd.Documents;

namespace PolhemMd.Settings;

/// <summary>Reads and writes <see cref="AppSettings"/> as JSON in the user's application data folder.</summary>
internal sealed class SettingsStore(string path)
{
    public string Path { get; } = path;

    /// <summary>The settings file in the operating system's per-user application data folder.</summary>
    public static SettingsStore ForCurrentUser()
    {
        var root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create);
        return new SettingsStore(System.IO.Path.Combine(root, "Polhem MD", "settings.json"));
    }

    /// <summary>Reads the settings, or returns the defaults when the file is missing or cannot be read.</summary>
    public AppSettings Load()
    {
        try
        {
            using var stream = File.OpenRead(Path);
            return JsonSerializer.Deserialize(stream, SettingsJsonContext.Default.AppSettings) ?? new AppSettings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        var json = JsonSerializer.Serialize(settings, SettingsJsonContext.Default.AppSettings);
        DocumentFile.Write(Path, new DocumentText(json, false));
    }
}
