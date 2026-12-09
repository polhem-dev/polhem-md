using System.Text;

namespace PolhemMd.Associations;

/// <summary>
/// Makes the app the default for Markdown files the freedesktop.org way: a desktop entry in the user's applications
/// folder, and the user's <c>mimeapps.list</c> naming it for the Markdown types. Any app may write these files, so
/// the app sets the default itself.
/// </summary>
/// <param name="dataHome">The user's data folder, <c>$XDG_DATA_HOME</c>.</param>
/// <param name="configHome">The user's configuration folder, <c>$XDG_CONFIG_HOME</c>.</param>
/// <param name="executable">The app's executable, which the desktop entry starts.</param>
/// <param name="desktops">The desktops in <c>$XDG_CURRENT_DESKTOP</c>, whose own <c>mimeapps.list</c> come first.</param>
/// <param name="icon">Opens the app's icon, which the desktop entry shows.</param>
internal sealed class LinuxDefaultApp(string dataHome, string configHome, string executable, IReadOnlyList<string> desktops, Func<Stream> icon)
    : IDefaultAppRegistration
{
    internal const string DesktopEntryName = "polhem-md.desktop";
    private const string IconName = "polhem-md";
    private const string DefaultSection = "Default Applications";
    private const string AddedSection = "Added Associations";
    private static readonly string[] s_markdownTypes = ["text/markdown", "text/x-markdown"];

    public Uri? SystemSettingsPage => null;

    internal string DesktopEntryPath => Path.Combine(dataHome, "applications", DesktopEntryName);

    internal string IconPath => Path.Combine(dataHome, "icons", "hicolor", "512x512", "apps", IconName + ".png");

    /// <summary>The registration for the current user, or <see langword="null"/> when the executable is not known.</summary>
    public static LinuxDefaultApp? ForCurrentUser(Func<Stream> icon)
    {
        if (DefaultApps.Executable() is not { } executable)
        {
            return null;
        }
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return new LinuxDefaultApp(
            XdgFolder("XDG_DATA_HOME", Path.Combine(home, ".local", "share")),
            XdgFolder("XDG_CONFIG_HOME", Path.Combine(home, ".config")),
            executable,
            (Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? string.Empty)
                .Split(':', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(d => d.ToLowerInvariant())
                .ToList(),
            icon);
    }

    public bool IsDefault() =>
        MimeAppsLists().Select(path => DefaultFor(path, s_markdownTypes[0])).FirstOrDefault(d => d is not null) == DesktopEntryName;

    public DefaultAppResult MakeDefault()
    {
        try
        {
            WriteDesktopEntry();
            WriteIcon();
            // A desktop's own list overrides the shared one, so every list that names a default for Markdown is
            // changed, and the shared one always.
            var lists = MimeAppsLists().Where(path => DefaultFor(path, s_markdownTypes[0]) is not null).ToList();
            var shared = Path.Combine(configHome, "mimeapps.list");
            if (!lists.Contains(shared))
            {
                lists.Add(shared);
            }
            foreach (var list in lists)
            {
                SetDefault(list);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return DefaultAppResult.Failed;
        }
        return IsDefault() ? DefaultAppResult.Default : DefaultAppResult.Failed;
    }

    public void Refresh()
    {
        try
        {
            if (File.Exists(DesktopEntryPath) && File.ReadAllText(DesktopEntryPath) != DesktopEntry())
            {
                WriteDesktopEntry();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The entry keeps its old path; making the app the default again in the settings writes it anew.
            return;
        }
    }

    /// <summary>The desktop entry, which starts this executable with the files opened.</summary>
    internal string DesktopEntry() =>
        $"""
        [Desktop Entry]
        Type=Application
        Name=Polhem MD
        Comment=Read and edit Markdown
        Exec={ExecValue(executable)} %F
        Icon={IconName}
        Terminal=false
        Categories=Office;TextEditor;Utility;
        MimeType={string.Join(';', s_markdownTypes)};

        """.ReplaceLineEndings("\n");

    /// <summary>
    /// The executable as the <c>Exec</c> key takes it: quoted, with the characters that are special inside quotes
    /// escaped, and then escaped again as a string value of the desktop entry.
    /// </summary>
    internal static string ExecValue(string path)
    {
        var quoted = new StringBuilder("\"");
        foreach (var c in path)
        {
            if (c is '"' or '`' or '$' or '\\')
            {
                quoted.Append('\\');
            }
            quoted.Append(c == '%' ? "%%" : c.ToString());
        }
        quoted.Append('"');
        return quoted.ToString().Replace("\\", "\\\\", StringComparison.Ordinal);
    }

    private void WriteDesktopEntry()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DesktopEntryPath)!);
        File.WriteAllText(DesktopEntryPath, DesktopEntry());
    }

    private void WriteIcon()
    {
        if (File.Exists(IconPath))
        {
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(IconPath)!);
        using var source = icon();
        using var target = File.Create(IconPath);
        source.CopyTo(target);
    }

    /// <summary>The user's lists in the order the system reads them: each current desktop's own, then the shared one.</summary>
    private IEnumerable<string> MimeAppsLists() =>
        desktops.Select(d => Path.Combine(configHome, $"{d}-mimeapps.list")).Append(Path.Combine(configHome, "mimeapps.list"));

    /// <summary>The first desktop entry a list names as the default for a type, or <see langword="null"/> when it names none.</summary>
    internal static string? DefaultFor(string path, string type)
    {
        if (!File.Exists(path))
        {
            return null;
        }
        var lines = File.ReadAllLines(path);
        var value = Find(lines, DefaultSection, type) is var (_, found) ? found : null;
        return value?.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
    }

    private static void SetDefault(string path)
    {
        var lines = File.Exists(path) ? File.ReadAllLines(path).ToList() : [];
        foreach (var type in s_markdownTypes)
        {
            Set(lines, DefaultSection, type, DesktopEntryName + ";");
            var added = Find(lines, AddedSection, type) is var (_, value) ? value : string.Empty;
            var others = added.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(e => e != DesktopEntryName);
            Set(lines, AddedSection, type, string.Join(';', others.Prepend(DesktopEntryName)) + ";");
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, string.Join('\n', lines) + "\n");
    }

    /// <summary>The line of a key in a section, and its value, or <see langword="null"/> when the section has no such key.</summary>
    private static (int Line, string Value)? Find(IReadOnlyList<string> lines, string section, string key)
    {
        var inSection = false;
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i].Trim();
            if (line.StartsWith('['))
            {
                inSection = line == $"[{section}]";
            }
            else if (inSection && line.Split('=', 2) is [var name, var value] && name.Trim() == key)
            {
                return (i, value.Trim());
            }
        }
        return null;
    }

    private static void Set(List<string> lines, string section, string key, string value)
    {
        if (Find(lines, section, key) is var (line, _))
        {
            lines[line] = $"{key}={value}";
            return;
        }
        var header = lines.FindIndex(l => l.Trim() == $"[{section}]");
        if (header < 0)
        {
            if (lines.Count > 0 && lines[^1].Trim().Length > 0)
            {
                lines.Add(string.Empty);
            }
            lines.Add($"[{section}]");
            lines.Add($"{key}={value}");
            return;
        }
        // After the section's last key, before the blank lines and the next section.
        var end = header + 1;
        for (var i = header + 1; i < lines.Count && !lines[i].Trim().StartsWith('['); i++)
        {
            if (lines[i].Trim().Length > 0)
            {
                end = i + 1;
            }
        }
        lines.Insert(end, $"{key}={value}");
    }

    private static string XdgFolder(string variable, string fallback) =>
        Environment.GetEnvironmentVariable(variable) is { Length: > 0 } value && Path.IsPathRooted(value) ? value : fallback;
}
