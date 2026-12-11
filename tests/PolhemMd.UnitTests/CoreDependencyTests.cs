namespace PolhemMd.UnitTests;

public sealed class CoreDependencyTests
{
    [Fact(DisplayName = "PolhemMd.Core references no Avalonia assembly, so every front end can share it")]
    public void CoreReferencesNoAvalonia()
    {
        var avalonia = typeof(FilePaths).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? "")
            .Where(n => n.StartsWith("Avalonia", StringComparison.Ordinal) || n.EndsWith(".Avalonia", StringComparison.Ordinal))
            .ToList();

        Assert.Equal("PolhemMd.Core", typeof(FilePaths).Assembly.GetName().Name);
        Assert.Empty(avalonia);
    }
}
