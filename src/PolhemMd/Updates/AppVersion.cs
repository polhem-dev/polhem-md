using System.Reflection;

namespace PolhemMd.Updates;

/// <summary>The version of the running app, and the version a release's tag names.</summary>
internal static class AppVersion
{
    /// <summary>The version the app was built as, such as <c>0.3.0</c>, without the commit the build adds after <c>+</c>.</summary>
    public static string Text { get; } = ReadText();

    /// <summary><see cref="Text"/> as a version to compare, or 0.0.0 when it cannot be read.</summary>
    public static Version Current { get; } = Parse(Text) ?? new Version(0, 0, 0);

    /// <summary>
    /// The version a tag or version text names, such as <c>v0.4.0</c> or <c>0.4</c>, with three parts so that 0.4 and
    /// 0.4.0 compare as equal; <see langword="null"/> when it names none. A pre-release or build suffix is ignored.
    /// </summary>
    public static Version? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }
        var core = text.Trim();
        if (core.StartsWith('v') || core.StartsWith('V'))
        {
            core = core[1..];
        }
        var end = core.IndexOfAny(['-', '+']);
        if (end >= 0)
        {
            core = core[..end];
        }
        return Version.TryParse(core, out var version) && core.Contains('.', StringComparison.Ordinal)
            ? new Version(version.Major, version.Minor, Math.Max(version.Build, 0))
            : null;
    }

    private static string ReadText()
    {
        var text = typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";
        var plus = text.IndexOf('+', StringComparison.Ordinal);
        return plus >= 0 ? text[..plus] : text;
    }
}
