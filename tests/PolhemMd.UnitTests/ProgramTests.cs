using System.Reflection;

namespace PolhemMd.UnitTests;

public sealed class ProgramTests
{
    [Fact(DisplayName = "The desktop app's entry point runs in a single-threaded apartment, which the Windows clipboard needs to copy")]
    public void EntryPointIsStaThread()
    {
        var entryPoint = typeof(PolhemMdApp).Assembly.EntryPoint;

        Assert.NotNull(entryPoint);
        Assert.NotNull(entryPoint.GetCustomAttribute<STAThreadAttribute>());
    }
}
