using Avalonia.Input;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class ShortcutsTests
{
    [Fact(DisplayName = "The command key is Command on macOS and Ctrl on Windows and Linux")]
    public void CommandModifier()
    {
        Assert.Equal(KeyModifiers.Meta, Shortcuts.CommandModifier(isMacOS: true));
        Assert.Equal(KeyModifiers.Control, Shortcuts.CommandModifier(isMacOS: false));
    }
}
