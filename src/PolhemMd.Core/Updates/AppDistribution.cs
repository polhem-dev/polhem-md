using System.Reflection;

namespace PolhemMd.Updates;

/// <summary>Where this build of the app is distributed, which the build records (<c>PolhemMdDistribution</c>).</summary>
internal static class AppDistribution
{
    /// <summary>The value the Mac App Store package gives the build.</summary>
    internal const string MacAppStoreName = "MacAppStore";

    /// <summary>
    /// Whether the build came from the Mac App Store, which updates the app itself. App Review does not allow an app
    /// from the store to look for its own updates, so the update check is left out.
    /// </summary>
    public static bool IsMacAppStore { get; } = Read() == MacAppStoreName;

    private static string? Read() =>
        typeof(AppDistribution).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "PolhemMdDistribution")?.Value;
}
