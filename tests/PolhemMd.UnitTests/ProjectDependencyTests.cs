using PolhemMd.Views;

namespace PolhemMd.UnitTests;

public sealed class ProjectDependencyTests
{
    [Fact(DisplayName = "PolhemMd.Core references no Avalonia assembly, so every front end can share it")]
    public void CoreReferencesNoAvalonia()
    {
        var avalonia = References(typeof(FilePaths))
            .Where(n => n.StartsWith("Avalonia", StringComparison.Ordinal) || n.EndsWith(".Avalonia", StringComparison.Ordinal))
            .ToList();

        Assert.Equal("PolhemMd.Core", typeof(FilePaths).Assembly.GetName().Name);
        Assert.Empty(avalonia);
    }

    [Fact(DisplayName = "PolhemMd.UI references no platform head of Avalonia, so phones and the browser can use its views")]
    public void UiReferencesNoPlatformHead()
    {
        string[] heads = ["Avalonia.Desktop", "Avalonia.Native", "Avalonia.Win32", "Avalonia.X11", "Avalonia.iOS", "Avalonia.Android", "Avalonia.Browser"];

        Assert.Equal("PolhemMd.UI", typeof(DocumentView).Assembly.GetName().Name);
        Assert.Empty(References(typeof(DocumentView)).Intersect(heads, StringComparer.Ordinal));
    }

    private static IEnumerable<string> References(Type type) =>
        type.Assembly.GetReferencedAssemblies().Select(a => a.Name ?? "");
}
